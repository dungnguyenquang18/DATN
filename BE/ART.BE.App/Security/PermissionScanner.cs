using ART.BE.BL.IdentityContext.Entities;
using ART.BE.DL;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace ART.BE.App.Security
{
    /// <summary>
    /// Quét toàn bộ action của API và đồng bộ vào bảng Permissions (chạy mỗi lần khởi động ứng dụng):
    /// thêm quyền mới, cập nhật tên/module, xóa quyền không còn action tương ứng (kèm các gán quyền của nó).
    /// </summary>
    public class PermissionScanner(
        IActionDescriptorCollectionProvider provider,
        AppDbContext db,
        ILogger<PermissionScanner> logger)
    {
        public record ScanResult(int Added, int Updated, int Removed, int Total);

        public async Task<ScanResult> ScanAsync(CancellationToken ct = default)
        {
            var scanned = provider.ActionDescriptors.Items
                .Select(PermissionResolver.Resolve)
                .Where(p => p != null)
                .GroupBy(p => p!.Code)
                .Select(g => g.First()!)
                .ToList();

            var now = DateTime.UtcNow;
            var existing = await db.Set<Permission>().ToListAsync(ct);
            var byCode = existing.ToDictionary(p => p.PermissionCode);
            int added = 0, updated = 0;

            foreach (var p in scanned)
            {
                if (byCode.TryGetValue(p.Code, out var e))
                {
                    if (e.PermissionName != p.Name || e.ModuleName != p.Module)
                    {
                        e.PermissionName = p.Name;
                        e.ModuleName = p.Module;
                        e.LastModifiedAt = now;
                        updated++;
                    }
                }
                else
                {
                    db.Set<Permission>().Add(new Permission
                    {
                        GuidId = Guid.NewGuid(),
                        PermissionCode = p.Code,
                        PermissionName = p.Name,
                        ModuleName = p.Module,
                        IsCustom = false,
                        CreatedAt = now,
                        CreatedBy = "system",
                        LastModifiedAt = now,
                        LastModifiedBy = "system"
                    });
                    added++;
                }
            }

            var codes = scanned.Select(p => p.Code).ToHashSet();
            var obsolete = existing.Where(e => !e.IsCustom && !codes.Contains(e.PermissionCode)).ToList();
            if (obsolete.Count > 0)
            {
                var ids = obsolete.Select(o => o.Id).ToList();
                await db.Set<RolePermission>().Where(rp => ids.Contains(rp.PermissionId)).ExecuteDeleteAsync(ct);
                await db.Set<UserPermission>().Where(up => ids.Contains(up.PermissionId)).ExecuteDeleteAsync(ct);
                db.Set<Permission>().RemoveRange(obsolete);
            }

            await db.SaveChangesAsync(ct);
            logger.LogInformation("Quét quyền: {Total} quyền (thêm {Added}, cập nhật {Updated}, xóa {Removed})",
                scanned.Count, added, updated, obsolete.Count);
            return new ScanResult(added, updated, obsolete.Count, scanned.Count);
        }
    }
}
