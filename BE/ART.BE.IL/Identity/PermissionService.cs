using ART.BE.BL.IdentityContext.DTOs;
using ART.BE.BL.IdentityContext.Entities;
using ART.BE.BL.IdentityContext.Enums;
using ART.BE.BL.IdentityContext.Services;
using ART.BE.DL;
using ART.BE.Shared.Exceptions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace ART.BE.IL.Identity
{
    public class PermissionService(AppDbContext db, IMemoryCache cache) : IPermissionService
    {
        private static readonly string AdminRole = nameof(RoleName.Admin);

        // Quyền của từng vai trò được cache ngắn hạn; đổi quyền trên instance này xóa cache ngay,
        // các instance khác nhận thay đổi sau tối đa CacheSeconds.
        private const int CacheSeconds = 30;
        private static string CacheKey(string roleName) => $"perm:role:{roleName}";

        public async Task<PermissionMatrixDto> GetMatrixAsync()
        {
            var roles = await db.Set<Role>().AsNoTracking().OrderBy(r => r.Id).ToListAsync();
            var userCounts = await db.Set<User>().AsNoTracking()
                .GroupBy(u => u.RoleId).Select(g => new { g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.Key, x => x.Count);

            var perms = await db.Set<Permission>().AsNoTracking()
                .OrderBy(p => p.ModuleName).ThenBy(p => p.PermissionName).ToListAsync();

            var links = await db.Set<RolePermission>().AsNoTracking()
                .Select(rp => new { rp.RoleId, rp.PermissionId }).ToListAsync();
            var permGuid = perms.ToDictionary(p => p.Id, p => p.GuidId);

            var dto = new PermissionMatrixDto();
            foreach (var r in roles)
            {
                var isAdmin = r.RoleName == AdminRole;
                dto.Roles.Add(new RoleSummaryDto
                {
                    Id = r.GuidId,
                    RoleName = r.RoleName,
                    Description = r.Description,
                    UserCount = userCounts.GetValueOrDefault(r.Id),
                    IsSuperAdmin = isAdmin
                });
                dto.Grants[r.GuidId] = isAdmin
                    ? perms.Select(p => p.GuidId).ToList()
                    : links.Where(l => l.RoleId == r.Id && permGuid.ContainsKey(l.PermissionId))
                           .Select(l => permGuid[l.PermissionId]).ToList();
            }

            dto.Modules = perms
                .GroupBy(p => p.ModuleName)
                .Select(g => new PermissionModulesDto
                {
                    ModuleName = g.Key,
                    Permissions = g.Select(p => new PermissionDto
                    {
                        Id = p.GuidId,
                        PermissionCode = p.PermissionCode,
                        PermissionName = p.PermissionName,
                        ModuleName = p.ModuleName,
                        IsCustom = p.IsCustom
                    }).ToList()
                }).ToList();

            return dto;
        }

        public async Task SetRolePermissionsAsync(Guid roleId, List<Guid> permissionIds)
        {
            var role = await GetEditableRoleAsync(roleId);
            var wanted = await db.Set<Permission>()
                .Where(p => permissionIds.Contains(p.GuidId)).Select(p => p.Id).ToListAsync();

            await db.Set<RolePermission>()
                .Where(rp => rp.RoleId == role.Id && !wanted.Contains(rp.PermissionId))
                .ExecuteDeleteAsync();

            var have = await db.Set<RolePermission>()
                .Where(rp => rp.RoleId == role.Id).Select(rp => rp.PermissionId).ToListAsync();
            var now = DateTime.UtcNow;
            foreach (var pid in wanted.Except(have))
                db.Set<RolePermission>().Add(NewLink(role.Id, pid, now));

            await db.SaveChangesAsync();
            cache.Remove(CacheKey(role.RoleName));
        }

        public async Task SetPermissionGrantAsync(Guid permissionId, Guid roleId, bool granted)
        {
            var role = await GetEditableRoleAsync(roleId);
            var perm = await db.Set<Permission>().FirstOrDefaultAsync(p => p.GuidId == permissionId)
                ?? throw CustomException.NotFound("Không tìm thấy quyền");

            var link = await db.Set<RolePermission>()
                .FirstOrDefaultAsync(rp => rp.RoleId == role.Id && rp.PermissionId == perm.Id);

            if (granted && link == null)
                db.Set<RolePermission>().Add(NewLink(role.Id, perm.Id, DateTime.UtcNow));
            else if (!granted && link != null)
                db.Set<RolePermission>().Remove(link);

            await db.SaveChangesAsync();
            cache.Remove(CacheKey(role.RoleName));
        }

        private static readonly string[] SystemRoles = [nameof(RoleName.Admin), nameof(RoleName.User), nameof(RoleName.Noc)];
        private static readonly System.Text.RegularExpressions.Regex RoleNamePattern =
            new(@"^[A-Za-z0-9_\-]{2,50}$", System.Text.RegularExpressions.RegexOptions.Compiled);

        private static string ValidateRoleName(string? name)
        {
            name = name?.Trim() ?? string.Empty;
            if (!RoleNamePattern.IsMatch(name))
                throw CustomException.BadRequest("Tên vai trò chỉ gồm chữ, số, gạch dưới hoặc gạch nối (2-50 ký tự)");
            return name;
        }

        private static string? CleanDescription(string? d)
        {
            d = d?.Trim();
            if (string.IsNullOrEmpty(d)) return null;
            return d.Length > 255 ? d[..255] : d;
        }

        public async Task<RoleSummaryDto> CreateRoleAsync(string roleName, string? description)
        {
            var name = ValidateRoleName(roleName);
            if (await db.Set<Role>().AnyAsync(r => r.RoleName.ToLower() == name.ToLower()))
                throw CustomException.BadRequest($"Vai trò '{name}' đã tồn tại");

            var now = DateTime.UtcNow;
            var role = new Role
            {
                GuidId = Guid.NewGuid(),
                RoleName = name,
                Description = CleanDescription(description),
                CreatedAt = now,
                CreatedBy = "system",
                LastModifiedAt = now,
                LastModifiedBy = "system"
            };
            db.Set<Role>().Add(role);
            await db.SaveChangesAsync();
            return ToSummary(role, 0);
        }

        public async Task<RoleSummaryDto> UpdateRoleAsync(Guid roleId, string roleName, string? description)
        {
            var role = await db.Set<Role>().FirstOrDefaultAsync(r => r.GuidId == roleId)
                ?? throw CustomException.NotFound("Không tìm thấy vai trò");

            var oldName = role.RoleName;
            var isSystem = SystemRoles.Contains(oldName);
            var newName = isSystem ? oldName : ValidateRoleName(roleName);

            if (!isSystem && !string.Equals(newName, oldName, StringComparison.OrdinalIgnoreCase)
                && await db.Set<Role>().AnyAsync(r => r.Id != role.Id && r.RoleName.ToLower() == newName.ToLower()))
                throw CustomException.BadRequest($"Vai trò '{newName}' đã tồn tại");

            role.RoleName = newName;
            role.Description = CleanDescription(description);
            role.LastModifiedAt = DateTime.UtcNow;
            await db.SaveChangesAsync();

            // Token đã cấp mang tên vai trò cũ: xóa cache quyền của cả tên cũ lẫn mới
            cache.Remove(CacheKey(oldName));
            cache.Remove(CacheKey(newName));

            var users = await db.Set<User>().CountAsync(u => u.RoleId == role.Id);
            return ToSummary(role, users);
        }

        public async Task DeleteRoleAsync(Guid roleId)
        {
            var role = await db.Set<Role>().FirstOrDefaultAsync(r => r.GuidId == roleId)
                ?? throw CustomException.NotFound("Không tìm thấy vai trò");

            if (SystemRoles.Contains(role.RoleName))
                throw CustomException.BadRequest("Không thể xóa vai trò hệ thống");

            var users = await db.Set<User>().CountAsync(u => u.RoleId == role.Id);
            if (users > 0)
                throw CustomException.BadRequest($"Vai trò đang được gán cho {users} người dùng. Hãy chuyển họ sang vai trò khác trước khi xóa");

            await db.Set<RolePermission>().Where(rp => rp.RoleId == role.Id).ExecuteDeleteAsync();
            db.Set<Role>().Remove(role);
            await db.SaveChangesAsync();
            cache.Remove(CacheKey(role.RoleName));
        }

        private static RoleSummaryDto ToSummary(Role r, int userCount) => new()
        {
            Id = r.GuidId,
            RoleName = r.RoleName,
            Description = r.Description,
            UserCount = userCount,
            IsSuperAdmin = r.RoleName == AdminRole
        };

        public async Task<bool> HasPermissionAsync(IEnumerable<string> roleNames, string permissionCode)
        {
            foreach (var roleName in roleNames.Distinct())
            {
                if (roleName == AdminRole) return true;
                var codes = await GetRoleCodesAsync(roleName);
                if (codes.Contains(permissionCode)) return true;
            }
            return false;
        }

        private async Task<HashSet<string>> GetRoleCodesAsync(string roleName)
        {
            var key = CacheKey(roleName);
            if (cache.TryGetValue(key, out HashSet<string>? hit) && hit != null) return hit;

            var codes = await (
                from rp in db.Set<RolePermission>().AsNoTracking()
                join r in db.Set<Role>().AsNoTracking() on rp.RoleId equals r.Id
                join p in db.Set<Permission>().AsNoTracking() on rp.PermissionId equals p.Id
                where r.RoleName == roleName
                select p.PermissionCode).ToListAsync();

            var set = codes.ToHashSet();
            cache.Set(key, set, TimeSpan.FromSeconds(CacheSeconds));
            return set;
        }

        private async Task<Role> GetEditableRoleAsync(Guid roleId)
        {
            var role = await db.Set<Role>().FirstOrDefaultAsync(r => r.GuidId == roleId)
                ?? throw CustomException.NotFound("Không tìm thấy vai trò");
            if (role.RoleName == AdminRole)
                throw CustomException.BadRequest("Vai trò Admin luôn có toàn quyền, không thể chỉnh sửa");
            return role;
        }

        private static RolePermission NewLink(long roleId, long permissionId, DateTime now) => new()
        {
            GuidId = Guid.NewGuid(),
            RoleId = roleId,
            PermissionId = permissionId,
            CreatedAt = now,
            CreatedBy = "system",
            LastModifiedAt = now,
            LastModifiedBy = "system"
        };
    }
}
