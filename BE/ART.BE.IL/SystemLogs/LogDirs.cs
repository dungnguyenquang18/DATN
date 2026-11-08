namespace ART.BE.IL.SystemLogs
{
    /// <summary>
    /// Thư mục log của App. Serilog ghi vào "logs/" tính từ thư mục làm việc hiện tại nên audit cũng dùng chung thư mục đó
    /// (trước đây audit dùng thư mục chứa file chạy nên hai loại log nằm hai nơi khi chạy từ Visual Studio).
    /// </summary>
    public static class LogDirs
    {
        public static string App { get; } = Path.Combine(Directory.GetCurrentDirectory(), "logs");

        public static string Audit { get; } =
            Environment.GetEnvironmentVariable("AUDIT_LOG_DIR") is { Length: > 0 } d ? d : App;
    }
}
