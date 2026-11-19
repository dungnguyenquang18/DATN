using Cronos;

namespace ART.BE.IL.BackgroundJob
{
    /// <summary>
    /// Cron: 5 trường (phút giờ ngày tháng thứ) hoặc 6 trường (giây ở đầu).
    /// Múi giờ lấy từ biến môi trường JOB_CRON_TIMEZONE (ví dụ Asia/Bangkok), mặc định UTC.
    /// </summary>
    public static class CronHelper
    {
        private static readonly (TimeZoneInfo Zone, string Name) Resolved = ResolveZone();

        /// Tên múi giờ đang dùng để hiểu biểu thức cron (hiển thị cho người dùng)
        public static string ZoneName => Resolved.Name;

        /// <exception cref="CronFormatException">Biểu thức không hợp lệ</exception>
        public static CronExpression Parse(string expression)
        {
            var parts = expression.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            var format = parts.Length == 6 ? CronFormat.IncludeSeconds : CronFormat.Standard;
            return CronExpression.Parse(string.Join(' ', parts), format);
        }

        /// Lần chạy kế tiếp (UTC) sau thời điểm fromUtc; null nếu không còn lần nào.
        /// <exception cref="CronFormatException">Biểu thức không hợp lệ</exception>
        public static DateTime? GetNextUtc(string expression, DateTime fromUtc) =>
            Parse(expression).GetNextOccurrence(fromUtc, Resolved.Zone);

        /// Các lần chạy kế tiếp (UTC), tối đa count lần.
        /// <exception cref="CronFormatException">Biểu thức không hợp lệ</exception>
        public static List<DateTime> GetNextUtcList(string expression, DateTime fromUtc, int count)
        {
            var cron = Parse(expression);
            var result = new List<DateTime>();
            var cursor = fromUtc;
            while (result.Count < count)
            {
                var next = cron.GetNextOccurrence(cursor, Resolved.Zone);
                if (next is null) break;
                result.Add(next.Value);
                cursor = next.Value;
            }
            return result;
        }

        private static (TimeZoneInfo, string) ResolveZone()
        {
            var id = Environment.GetEnvironmentVariable("JOB_CRON_TIMEZONE");
            if (string.IsNullOrWhiteSpace(id)) return (TimeZoneInfo.Utc, "UTC");
            try { return (TimeZoneInfo.FindSystemTimeZoneById(id.Trim()), id.Trim()); }
            catch { return (TimeZoneInfo.Utc, "UTC"); }
        }
    }
}
