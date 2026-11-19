using Microsoft.Extensions.Logging;
using StackExchange.Redis;
using System.Text.RegularExpressions;

namespace ART.BE.IL.Traffic
{
    /// <summary>
    /// Thống kê lưu lượng trên Redis (mốc thời gian theo UTC):
    ///  traffic:h:{yyyyMMddHH}  hash đếm theo giờ (giữ 35 ngày)      traffic:d:{yyyyMMdd}  hash đếm theo ngày (giữ 400 ngày)
    ///  traffic:uv:{yyyyMMdd}   HyperLogLog số IP khác nhau/ngày      traffic:ip:{yyyyMMdd}  top IP, top đường dẫn
    ///  traffic:rl:{ip}:{yyyyMMddHHmm}  bộ đếm giới hạn request theo phút
    /// Các trường hash: page, api, s2, s3, s4, s5, blocked, ms (tổng thời gian xử lý), n (số request đo thời gian).
    /// Ghi nhận kiểu "bắn và quên": lỗi Redis không bao giờ làm hỏng request.
    /// </summary>
    public sealed class TrafficStats(IConnectionMultiplexer redis, ILogger<TrafficStats> logger)
    {
        private static readonly Regex IdSegment = new(@"/(\d+|[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12})(?=/|$)", RegexOptions.Compiled);
        private static readonly TimeSpan VisitGap = TimeSpan.FromMinutes(10);
        private static readonly TimeSpan HourTtl = TimeSpan.FromDays(35);
        private static readonly TimeSpan DayTtl = TimeSpan.FromDays(400);

        private static string H(DateTime t) => $"traffic:h:{t:yyyyMMddHH}";
        private static string D(DateTime t) => $"traffic:d:{t:yyyyMMdd}";

        /// <summary>true nếu là yêu cầu API; false là trang; null là tài nguyên tĩnh/không tính</summary>
        public static bool? Classify(string path)
        {
            if (path.StartsWith("/api/", StringComparison.OrdinalIgnoreCase)) return true;
            var last = path[(path.LastIndexOf('/') + 1)..];
            return last.Contains('.') ? null : false;
        }

        public void Record(string ip, string path, int status, long ms)
        {
            var isApi = Classify(path);
            if (isApi == null) return;
            try
            {
                var now = DateTime.UtcNow;
                var rdb = redis.GetDatabase();

                // Một lượt truy cập = các request của cùng một IP cách nhau dưới 10 phút (mỗi request làm mới mốc chờ)
                var visitKey = $"traffic:vs:{ip}";
                var newVisit = !rdb.KeyExists(visitKey);
                rdb.StringSet(visitKey, "1", VisitGap, flags: CommandFlags.FireAndForget);

                var b = rdb.CreateBatch();
                const CommandFlags F = CommandFlags.FireAndForget;
                var sc = status >= 500 ? "s5" : status >= 400 ? "s4" : status >= 300 ? "s3" : "s2";

                foreach (var (key, ttl) in new[] { (H(now), HourTtl), (D(now), DayTtl) })
                {
                    b.HashIncrementAsync(key, isApi.Value ? "api" : "page", 1, F);
                    b.HashIncrementAsync(key, sc, 1, F);
                    b.HashIncrementAsync(key, "ms", ms, F);
                    b.HashIncrementAsync(key, "n", 1, F);
                    if (newVisit) b.HashIncrementAsync(key, "visits", 1, F);
                    b.KeyExpireAsync(key, ttl, F);
                }

                var day = now.ToString("yyyyMMdd");
                b.HyperLogLogAddAsync($"traffic:uv:{day}", ip, F);
                b.KeyExpireAsync($"traffic:uv:{day}", HourTtl, F);
                b.SortedSetIncrementAsync($"traffic:ip:{day}", ip, 1, F);
                b.KeyExpireAsync($"traffic:ip:{day}", HourTtl, F);
                // Chỉ ghi đường dẫn hợp lệ để kẻ dò đường (404 ngẫu nhiên) không làm phình tập dữ liệu
                if (status < 404)
                {
                    b.SortedSetIncrementAsync($"traffic:path:{day}", IdSegment.Replace(path.ToLowerInvariant(), "/{id}"), 1, F);
                    b.KeyExpireAsync($"traffic:path:{day}", HourTtl, F);
                }
                if (newVisit)
                {
                    b.SortedSetIncrementAsync($"traffic:ipv:{day}", ip, 1, F);
                    b.KeyExpireAsync($"traffic:ipv:{day}", HourTtl, F);
                }

                b.Execute();
            }
            catch (Exception ex) { logger.LogDebug(ex, "Không ghi được thống kê lưu lượng"); }
        }

        /// <summary>Ghi nhận request bị chặn/giới hạn (không tính vào lượt truy cập)</summary>
        public void RecordBlocked(string ip)
        {
            try
            {
                var now = DateTime.UtcNow;
                var b = redis.GetDatabase().CreateBatch();
                const CommandFlags F = CommandFlags.FireAndForget;
                b.HashIncrementAsync(H(now), "blocked", 1, F);
                b.KeyExpireAsync(H(now), HourTtl, F);
                b.HashIncrementAsync(D(now), "blocked", 1, F);
                b.KeyExpireAsync(D(now), DayTtl, F);
                b.SortedSetIncrementAsync($"traffic:ipb:{now:yyyyMMdd}", ip, 1, F);
                b.KeyExpireAsync($"traffic:ipb:{now:yyyyMMdd}", HourTtl, F);
                b.Execute();
            }
            catch (Exception ex) { logger.LogDebug(ex, "Không ghi được thống kê chặn"); }
        }

        /// <summary>Tăng bộ đếm request của IP trong phút hiện tại. Lỗi Redis trả 0 (không giới hạn).</summary>
        public async Task<long> IncrementRateAsync(string ip)
        {
            try
            {
                var db = redis.GetDatabase();
                var key = $"traffic:rl:{ip}:{DateTime.UtcNow:yyyyMMddHHmm}";
                var count = await db.StringIncrementAsync(key);
                if (count == 1) await db.KeyExpireAsync(key, TimeSpan.FromSeconds(90), CommandFlags.FireAndForget);
                return count;
            }
            catch (Exception ex)
            {
                logger.LogDebug(ex, "Không đếm được request của IP");
                return 0;
            }
        }

        public sealed record Bucket(DateTime TsUtc, long Page, long Api, long S2, long S3, long S4, long S5, long Blocked, double AvgMs, long UniqueIps, long Visits);

        private static Bucket ToBucket(DateTime ts, HashEntry[] e, long uv)
        {
            long G(string f) => e.FirstOrDefault(x => x.Name == f).Value is { IsNull: false } v && (long)v > 0 ? (long)v : 0;
            var n = G("n");
            return new Bucket(ts, G("page"), G("api"), G("s2"), G("s3"), G("s4"), G("s5"), G("blocked"), n > 0 ? Math.Round((double)G("ms") / n, 1) : 0, uv, G("visits"));
        }

        /// <summary>24 giờ gần nhất, mỗi giờ một mốc (UniqueIps không có theo giờ nên để 0)</summary>
        public async Task<List<Bucket>> GetHourlyAsync(int hours = 24)
        {
            var db = redis.GetDatabase();
            var start = DateTime.UtcNow.Date.AddHours(DateTime.UtcNow.Hour - (hours - 1));
            var times = Enumerable.Range(0, hours).Select(i => start.AddHours(i)).ToList();
            var tasks = times.Select(t => db.HashGetAllAsync(H(t))).ToList();
            await Task.WhenAll(tasks);
            return times.Select((t, i) => ToBucket(t, tasks[i].Result, 0)).ToList();
        }

        /// <summary>N ngày gần nhất, mỗi ngày một mốc kèm số IP khác nhau</summary>
        public async Task<List<Bucket>> GetDailyAsync(int days)
        {
            var db = redis.GetDatabase();
            var start = DateTime.UtcNow.Date.AddDays(-(days - 1));
            var times = Enumerable.Range(0, days).Select(i => start.AddDays(i)).ToList();
            var hashes = times.Select(t => db.HashGetAllAsync(D(t))).ToList();
            var uvs = times.Select(t => db.HyperLogLogLengthAsync($"traffic:uv:{t:yyyyMMdd}")).ToList();
            await Task.WhenAll(hashes.Cast<Task>().Concat(uvs));
            return times.Select((t, i) => ToBucket(t, hashes[i].Result, uvs[i].Result)).ToList();
        }

        private static Bucket Merge(DateTime ts, IEnumerable<Bucket> items) => items.Aggregate(
            new Bucket(DateTime.SpecifyKind(ts, DateTimeKind.Utc), 0, 0, 0, 0, 0, 0, 0, 0, 0, 0),
            (a, b) => a with
            {
                Page = a.Page + b.Page, Api = a.Api + b.Api, S2 = a.S2 + b.S2, S3 = a.S3 + b.S3, S4 = a.S4 + b.S4,
                S5 = a.S5 + b.S5, Blocked = a.Blocked + b.Blocked, Visits = a.Visits + b.Visits
            });

        /// <summary>
        /// N ngày gần nhất theo ngày địa phương của người xem (tzMinutes = độ lệch so với UTC, vd +420): gộp từ số liệu theo giờ.
        /// TsUtc của mỗi mốc là thời điểm 00:00 địa phương của ngày đó, nên trình duyệt đổi ra đúng ngày. Chỉ có dữ liệu 35 ngày gần nhất.
        /// </summary>
        public async Task<List<Bucket>> GetLocalDailyAsync(int days, int tzMinutes)
        {
            tzMinutes = Math.Clamp(tzMinutes, -840, 840);
            var firstLocal = DateTime.UtcNow.AddMinutes(tzMinutes).Date.AddDays(-(days - 1));
            var hours = Math.Min(35 * 24, (int)Math.Ceiling((DateTime.UtcNow - firstLocal.AddMinutes(-tzMinutes)).TotalHours) + 1);
            var hourly = await GetHourlyAsync(hours);
            return Enumerable.Range(0, days).Select(i => firstLocal.AddDays(i))
                .Select(d => Merge(d.AddMinutes(-tzMinutes), hourly.Where(b => b.TsUtc.AddMinutes(tzMinutes).Date == d)))
                .ToList();
        }

        /// <summary>12 tháng gần nhất theo giờ địa phương, gộp từ số liệu theo ngày (UTC) nên ranh giới tháng chỉ gần đúng</summary>
        public async Task<List<Bucket>> GetLocalMonthlyAsync(int months, int tzMinutes)
        {
            tzMinutes = Math.Clamp(tzMinutes, -840, 840);
            var nowLocal = DateTime.UtcNow.AddMinutes(tzMinutes);
            var first = new DateTime(nowLocal.Year, nowLocal.Month, 1).AddMonths(-(months - 1));
            var daily = await GetDailyAsync(365);
            return Enumerable.Range(0, months).Select(i => first.AddMonths(i))
                .Select(m => Merge(m.AddMinutes(-tzMinutes), daily.Where(b =>
                {
                    var l = b.TsUtc.AddMinutes(tzMinutes);
                    return l.Year == m.Year && l.Month == m.Month;
                })))
                .ToList();
        }

        public async Task<Bucket> GetTodayAsync() => (await GetDailyAsync(1))[0];

        /// <summary>Top theo tổng của N ngày gần nhất (mỗi ngày lấy tối đa perDay phần tử đầu rồi cộng lại)</summary>
        public async Task<List<(string Key, long Count)>> GetTopAsync(string kind, int take = 10, int days = 1, int perDay = 50)
        {
            var db = redis.GetDatabase();
            var tasks = Enumerable.Range(0, days).Select(i =>
                db.SortedSetRangeByRankWithScoresAsync($"traffic:{kind}:{DateTime.UtcNow.Date.AddDays(-i):yyyyMMdd}", 0, perDay - 1, Order.Descending)).ToList();
            await Task.WhenAll(tasks);
            return tasks.SelectMany(t => t.Result)
                .GroupBy(r => r.Element.ToString())
                .Select(g => (g.Key, (long)g.Sum(r => r.Score)))
                .OrderByDescending(x => x.Item2).Take(take).ToList();
        }

        /// <summary>Số IP khác nhau trong N ngày gần nhất (HyperLogLog gộp nhiều ngày, không cộng trùng)</summary>
        public async Task<long> GetUniqueAsync(int days)
        {
            var keys = Enumerable.Range(0, days).Select(i => (RedisKey)$"traffic:uv:{DateTime.UtcNow.Date.AddDays(-i):yyyyMMdd}").ToArray();
            return await redis.GetDatabase().HyperLogLogLengthAsync(keys);
        }
    }
}
