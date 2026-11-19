using System.Text.RegularExpressions;

namespace ART.BE.BL.JobContext.Worker
{
    /// <summary>
    /// Đọc khoảng thời gian dạng chuỗi có đơn vị: "90m" (phút), "12h" (giờ), "7d" (ngày); cho phép ghép "1d12h", "2h30m".
    /// </summary>
    public static class WorkerDuration
    {
        private static readonly Regex Token = new(@"(\d+)\s*([dhm])", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private const double MaxMinutes = 36500d * 24 * 60;        // 100 năm: chặn tràn số

        public static bool TryParse(string? text, out TimeSpan value)
        {
            value = default;
            if (string.IsNullOrWhiteSpace(text)) return false;

            // Sau khi bỏ các cụm "số+đơn vị" không được còn ký tự lạ
            if (Token.Replace(text, "").Trim().Length != 0) return false;

            var matches = Token.Matches(text);
            if (matches.Count == 0) return false;

            double minutes = 0;
            foreach (Match m in matches)
            {
                if (!long.TryParse(m.Groups[1].Value, out var n)) return false;
                minutes += char.ToLowerInvariant(m.Groups[2].Value[0]) switch
                {
                    'd' => n * 1440d,
                    'h' => n * 60d,
                    _ => (double)n
                };
                if (minutes > MaxMinutes) return false;
            }

            if (minutes <= 0) return false;
            value = TimeSpan.FromMinutes(minutes);
            return true;
        }

        /// <summary>TimeSpan -> "1d12h30m" (chỉ in các phần khác 0)</summary>
        public static string Format(TimeSpan t)
        {
            var totalMinutes = (long)Math.Round(t.TotalMinutes);
            if (totalMinutes <= 0) return "0m";
            var d = totalMinutes / 1440;
            var h = totalMinutes % 1440 / 60;
            var m = totalMinutes % 60;
            return (d > 0 ? $"{d}d" : "") + (h > 0 ? $"{h}h" : "") + (m > 0 ? $"{m}m" : "");
        }
    }
}
