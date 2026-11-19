using ART.BE.IL.BackgroundJob;
using System.Text;

namespace ART.BE.JobRunner.Services
{
    /// <summary>
    /// Ghi log của một lần chạy ra file (xem JobLogStore). Mọi lỗi ghi file đều bị nuốt:
    /// log hỏng không bao giờ được làm hỏng job.
    /// Mỗi dòng: "2026-11-07T09:30:12.123Z [INF] nội dung". Dòng nối tiếp (stack trace...) thụt vào 4 dấu cách.
    /// </summary>
    public sealed class RunLogWriter : IDisposable
    {
        private readonly object _lock = new();
        private readonly StreamWriter? _writer;

        public RunLogWriter(string relativePath, ILogger logger)
        {
            try
            {
                var full = JobLogStore.ResolveFullPath(relativePath)
                           ?? throw new InvalidOperationException("Đường dẫn log nằm ngoài thư mục log");
                Directory.CreateDirectory(Path.GetDirectoryName(full)!);
                var stream = new FileStream(full, FileMode.Append, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete);
                _writer = new StreamWriter(stream, new UTF8Encoding(false)) { AutoFlush = true, NewLine = "\n" };
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Không mở được file log {Path}, run vẫn chạy bình thường", relativePath);
            }
        }

        public void Info(string message) => Write("INF", message);
        public void Warn(string message) => Write("WRN", message);
        public void Error(string message) => Write("ERR", message);

        private void Write(string level, string message)
        {
            if (_writer is null) return;
            try
            {
                var ts = DateTime.UtcNow.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'");
                var lines = message.Replace("\r\n", "\n").Split('\n');
                lock (_lock)
                {
                    _writer.WriteLine($"{ts} [{level}] {lines[0]}");
                    for (var i = 1; i < lines.Length; i++) _writer.WriteLine("    " + lines[i]);
                }
            }
            catch { /* bỏ qua */ }
        }

        public void Dispose()
        {
            try { lock (_lock) _writer?.Dispose(); } catch { }
        }
    }
}
