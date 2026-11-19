using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using ART.BE.BL.SystemContext.Entities;
using ART.BE.DL;
using Microsoft.EntityFrameworkCore;

namespace ART.BE.IL.Traffic
{
    /// <summary>
    /// Danh sách IP bị chặn lưu ở bảng BlockedIps; giữ bản sao trong bộ nhớ, nạp lại mỗi 5 giây
    /// (nhiều instance đồng bộ với nhau trong tối đa 5 giây). Thay đổi trên instance này có hiệu lực ngay.
    /// </summary>
    public sealed class IpBlockService(IServiceScopeFactory sf, ILogger<IpBlockService> logger)
    {
        private volatile HashSet<string> _blocked = [];
        private DateTime _loadedAt = DateTime.MinValue;
        private DateTime _lastCleanup = DateTime.MinValue;
        private readonly SemaphoreSlim _gate = new(1, 1);

        public async ValueTask<bool> IsBlockedAsync(string ip)
        {
            await EnsureFreshAsync();
            return _blocked.Contains(ip);
        }

        private async ValueTask EnsureFreshAsync()
        {
            if ((DateTime.UtcNow - _loadedAt).TotalSeconds < 5) return;
            if (!await _gate.WaitAsync(0)) return;
            try { await ReloadAsync(); }
            catch (Exception ex) { logger.LogWarning(ex, "Không nạp được danh sách IP bị chặn"); }
            finally { _loadedAt = DateTime.UtcNow; _gate.Release(); }
        }

        private async Task ReloadAsync()
        {
            using var scope = sf.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var now = DateTime.UtcNow;

            _blocked = (await db.Set<BlockedIp>().AsNoTracking()
                .Where(b => b.ExpiresAtUtc == null || b.ExpiresAtUtc > now)
                .Select(b => b.Ip).ToListAsync()).ToHashSet();

            // Mỗi giờ xóa các dòng đã hết hạn quá 1 ngày
            if ((now - _lastCleanup).TotalHours >= 1)
            {
                _lastCleanup = now;
                var old = now.AddDays(-1);
                await db.Set<BlockedIp>().Where(b => b.ExpiresAtUtc != null && b.ExpiresAtUtc < old).ExecuteDeleteAsync();
            }
        }

        /// <summary>Chặn một IP. duration = null: vĩnh viễn. Không hạ cấp một lệnh chặn vĩnh viễn thành tạm thời.</summary>
        public async Task BlockAsync(string ip, string? reason, string source, TimeSpan? duration)
        {
            using var scope = sf.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var now = DateTime.UtcNow;
            var expires = duration == null ? (DateTime?)null : now + duration.Value;

            var row = await db.Set<BlockedIp>().FirstOrDefaultAsync(b => b.Ip == ip);
            if (row == null)
            {
                db.Set<BlockedIp>().Add(new BlockedIp
                {
                    GuidId = Guid.NewGuid(), Ip = ip, Reason = Trim(reason), Source = source, ExpiresAtUtc = expires,
                    CreatedAt = now, CreatedBy = source, LastModifiedAt = now, LastModifiedBy = source
                });
            }
            else
            {
                var stillPermanent = row.ExpiresAtUtc == null;
                if (stillPermanent && expires != null) return;
                row.Reason = Trim(reason);
                row.Source = source;
                row.ExpiresAtUtc = expires;
                row.LastModifiedAt = now;
                row.LastModifiedBy = source;
            }

            try { await db.SaveChangesAsync(); }
            catch (DbUpdateException) { /* hai request cùng chặn một IP: bản còn lại đã ghi */ }

            _blocked = new HashSet<string>(_blocked) { ip };
        }

        public async Task<bool> UnblockAsync(Guid id)
        {
            using var scope = sf.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var row = await db.Set<BlockedIp>().FirstOrDefaultAsync(b => b.GuidId == id);
            if (row == null) return false;

            db.Set<BlockedIp>().Remove(row);
            await db.SaveChangesAsync();

            var copy = new HashSet<string>(_blocked);
            copy.Remove(row.Ip);
            _blocked = copy;
            return true;
        }

        private static string? Trim(string? s) => string.IsNullOrWhiteSpace(s) ? null : (s.Trim().Length > 255 ? s.Trim()[..255] : s.Trim());
    }
}
