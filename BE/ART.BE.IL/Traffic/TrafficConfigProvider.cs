using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using ART.BE.BL.SystemContext.Entities;
using ART.BE.BL.SystemContext.Utils;
using ART.BE.DL;
using Microsoft.EntityFrameworkCore;

namespace ART.BE.IL.Traffic
{
    public sealed record TrafficConfig(bool Tracking, int RatePerMin, int AutoBlockMinutes, HashSet<string> Whitelist)
    {
        public static TrafficConfig Default => new(true, 300, 15, ["127.0.0.1", "::1"]);
    }

    /// <summary>Đọc cấu hình lưu lượng từ bảng Settings, cache trong bộ nhớ 10 giây (middleware gọi mỗi request)</summary>
    public sealed class TrafficConfigProvider(IServiceScopeFactory sf, ILogger<TrafficConfigProvider> logger)
    {
        private static readonly string[] Keys =
        [
            TrafficConfigKeys.TRACKING_ENABLED, TrafficConfigKeys.RATE_LIMIT_PER_MIN,
            TrafficConfigKeys.AUTO_BLOCK_MINUTES, TrafficConfigKeys.IP_WHITELIST
        ];

        private volatile TrafficConfig _cfg = TrafficConfig.Default;
        private DateTime _loadedAt = DateTime.MinValue;
        private readonly SemaphoreSlim _gate = new(1, 1);

        public void Invalidate() => _loadedAt = DateTime.MinValue;

        public async ValueTask<TrafficConfig> GetAsync()
        {
            if ((DateTime.UtcNow - _loadedAt).TotalSeconds < 10) return _cfg;
            if (!await _gate.WaitAsync(0)) return _cfg;          // đã có luồng khác đang nạp: dùng bản cũ
            try
            {
                using var scope = sf.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var map = await db.Set<Setting>().AsNoTracking()
                    .Where(s => Keys.Contains(s.Key))
                    .ToDictionaryAsync(s => s.Key, s => s.Value);

                var def = TrafficConfig.Default;
                _cfg = new TrafficConfig(
                    !map.TryGetValue(TrafficConfigKeys.TRACKING_ENABLED, out var t) || !bool.TryParse(t, out var tb) || tb,
                    map.TryGetValue(TrafficConfigKeys.RATE_LIMIT_PER_MIN, out var r) && int.TryParse(r, out var ri) ? Math.Max(0, ri) : def.RatePerMin,
                    map.TryGetValue(TrafficConfigKeys.AUTO_BLOCK_MINUTES, out var a) && int.TryParse(a, out var ai) ? Math.Max(0, ai) : def.AutoBlockMinutes,
                    map.TryGetValue(TrafficConfigKeys.IP_WHITELIST, out var w)
                        ? w.Split([',', ';', ' ', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToHashSet()
                        : def.Whitelist);
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Không đọc được cấu hình lưu lượng, dùng giá trị đang có");
            }
            finally
            {
                _loadedAt = DateTime.UtcNow;
                _gate.Release();
            }
            return _cfg;
        }
    }
}
