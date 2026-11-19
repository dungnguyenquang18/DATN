using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using ART.BE.BL.SystemContext.Entities;
using ART.BE.BL.SystemContext.Utils;
using ART.BE.DL;
using Microsoft.EntityFrameworkCore;

namespace ART.BE.IL.SystemLogs
{
    public sealed record LogConfig(bool AuditEnabled, int RetentionDays, int ErrorMinStatus)
    {
        public static LogConfig Default => new(true,
            int.TryParse(Environment.GetEnvironmentVariable("AUDIT_LOG_RETENTION_DAYS"), out var d) && d > 0 ? d : 90, 400);
    }

    /// <summary>Đọc cấu hình nhật ký từ bảng Settings, cache trong bộ nhớ 10 giây</summary>
    public sealed class LogConfigProvider(IServiceScopeFactory sf, ILogger<LogConfigProvider> logger)
    {
        private static readonly string[] Keys = [LogConfigKeys.AUDIT_ENABLED, LogConfigKeys.AUDIT_RETENTION_DAYS, LogConfigKeys.ERROR_LOG_MIN_STATUS];

        private volatile LogConfig _cfg = LogConfig.Default;
        private DateTime _loadedAt = DateTime.MinValue;
        private readonly SemaphoreSlim _gate = new(1, 1);

        public async ValueTask<LogConfig> GetAsync()
        {
            if ((DateTime.UtcNow - _loadedAt).TotalSeconds < 10) return _cfg;
            if (!await _gate.WaitAsync(0)) return _cfg;
            try
            {
                using var scope = sf.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var map = await db.Set<Setting>().AsNoTracking().Where(s => Keys.Contains(s.Key)).ToDictionaryAsync(s => s.Key, s => s.Value);
                var def = LogConfig.Default;
                _cfg = new LogConfig(
                    !map.TryGetValue(LogConfigKeys.AUDIT_ENABLED, out var e) || !bool.TryParse(e, out var eb) || eb,
                    map.TryGetValue(LogConfigKeys.AUDIT_RETENTION_DAYS, out var r) && int.TryParse(r, out var ri) && ri > 0 ? ri : def.RetentionDays,
                    map.TryGetValue(LogConfigKeys.ERROR_LOG_MIN_STATUS, out var m) && int.TryParse(m, out var mi) ? Math.Max(0, mi) : def.ErrorMinStatus);
            }
            catch (Exception ex) { logger.LogWarning(ex, "Không đọc được cấu hình nhật ký, dùng giá trị đang có"); }
            finally { _loadedAt = DateTime.UtcNow; _gate.Release(); }
            return _cfg;
        }
    }
}
