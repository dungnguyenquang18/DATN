using System.Text.Json;

namespace ART.BE.IL.SystemLogs
{
    /// <summary>
    /// Ghi một dòng JSON (JSON Lines) vào logs/audit-yyyyMMdd.log. Dùng chung cho AuditFilter (thao tác thay đổi dữ liệu)
    /// và TrafficMiddleware (request lỗi / bị chặn) để màn Nhật ký hệ thống xem được mọi request lỗi mà thống kê đã đếm.
    /// Số ngày giữ file lấy từ cấu hình AUDIT_RETENTION_DAYS (tab Cấu hình của trang Nhật ký).
    /// </summary>
    public static class AuditLogWriter
    {
        private static readonly object Gate = new();
        private static DateTime _lastCleanup = DateTime.MinValue;

        public static void Write(object entry, int retentionDays = 90)
        {
            try
            {
                var line = JsonSerializer.Serialize(entry);
                var dir = LogDirs.Audit;
                lock (Gate)
                {
                    Directory.CreateDirectory(dir);
                    File.AppendAllText(Path.Combine(dir, $"audit-{DateTime.UtcNow:yyyyMMdd}.log"), line + Environment.NewLine);
                    Cleanup(dir, retentionDays);
                }
            }
            catch
            {
                // Ghi nhật ký không bao giờ được làm hỏng request
            }
        }

        // Mỗi ngày dọn một lần các file audit quá hạn
        private static void Cleanup(string dir, int days)
        {
            if ((DateTime.UtcNow - _lastCleanup).TotalHours < 24) return;
            _lastCleanup = DateTime.UtcNow;

            var cutoff = DateTime.UtcNow.AddDays(-days);
            foreach (var f in Directory.EnumerateFiles(dir, "audit-*.log"))
            {
                try { if (File.GetLastWriteTimeUtc(f) < cutoff) File.Delete(f); } catch { }
            }
        }
    }
}
