using System.Text;

namespace ART.BE.IL.BackgroundJob
{
    /// <summary>
    /// Nơi lưu log từng lần chạy: một file mỗi run, dạng {thư mục gốc}/{yyyyMMdd}/run-{id}.log.
    /// Runner ghi, App đọc. Hai bên phải thấy cùng một thư mục (cùng máy, hoặc ổ đĩa chia sẻ).
    /// Thư mục gốc: biến môi trường JOB_LOG_DIR; nếu không đặt thì dùng thư mục "job-logs" cạnh file .env.
    /// </summary>
    public static class JobLogStore
    {
        private static readonly Lazy<string> RootDir = new(ResolveRoot);
        public const int DEFAULT_MAX_BYTES = 256 * 1024;

        public static string Root => RootDir.Value;

        /// Đường dẫn tương đối (dùng dấu /) lưu vào JobRun.LogPath
        public static string NewRelativePath(long runId, DateTime utcNow) => $"{utcNow:yyyyMMdd}/run-{runId}.log";

        /// Đường dẫn đầy đủ; null nếu trỏ ra ngoài thư mục log (chặn path traversal)
        public static string? ResolveFullPath(string relativePath)
        {
            var root = Path.GetFullPath(Root).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                       + Path.DirectorySeparatorChar;
            var full = Path.GetFullPath(Path.Combine(root, relativePath));
            var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
            return full.StartsWith(root, comparison) ? full : null;
        }

        public sealed record ReadResult(bool Exists, string Content, long NextOffset, long Size, bool Truncated);

        /// <summary>
        /// Đọc log từ vị trí byte offset (để client đọc nối tiếp khi run đang chạy).
        /// offset &lt; 0: đọc phần cuối file (tối đa maxBytes), bỏ dòng đầu bị cắt dở.
        /// Luôn dừng ở cuối dòng cuối cùng đã ghi xong, không trả dòng dở dang.
        /// </summary>
        public static async Task<ReadResult> ReadAsync(string relativePath, long offset, int maxBytes = DEFAULT_MAX_BYTES, CancellationToken ct = default)
        {
            var full = ResolveFullPath(relativePath);
            if (full is null || !File.Exists(full)) return new ReadResult(false, "", 0, 0, false);

            await using var fs = new FileStream(full, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            return await ReadCoreAsync(fs.Length, async (start, count, token) =>
            {
                var buffer = new byte[count];
                fs.Seek(start, SeekOrigin.Begin);
                var read = 0;
                while (read < count)
                {
                    var n = await fs.ReadAsync(buffer.AsMemory(read, count - read), token);
                    if (n == 0) break;
                    read += n;
                }
                return read == count ? buffer : buffer[..read];
            }, offset, maxBytes, ct);
        }

        /// <summary>
        /// Lõi đọc log theo khoảng byte, không phụ thuộc nơi lưu (file cục bộ hay S3).
        /// readRange(start, count) trả về tối đa count byte bắt đầu từ start.
        /// </summary>
        public static async Task<ReadResult> ReadCoreAsync(
            long size, Func<long, int, CancellationToken, Task<byte[]>> readRange, long offset, int maxBytes, CancellationToken ct)
        {
            var truncated = false;

            if (offset < 0)
            {
                offset = Math.Max(0, size - maxBytes);
                truncated = offset > 0;
            }
            else if (offset > size)
            {
                offset = 0;                    // file bị thay mới: đọc lại từ đầu
            }

            var toRead = (int)Math.Min(maxBytes, size - offset);
            if (toRead <= 0) return new ReadResult(true, "", offset, size, false);

            var buffer = await readRange(offset, toRead, ct);
            var read = buffer.Length;
            if (read == 0) return new ReadResult(true, "", offset, size, false);

            var start = 0;
            if (truncated)
            {
                // Bắt đầu giữa file: bỏ phần dòng dở ở đầu
                var firstNewline = Array.IndexOf(buffer, (byte)'\n', 0, read);
                start = firstNewline >= 0 ? firstNewline + 1 : read;
            }

            var end = read;
            var lastNewline = Array.LastIndexOf(buffer, (byte)'\n', read - 1);
            if (lastNewline >= start) end = lastNewline + 1;
            else if (read < maxBytes) end = start;      // chưa có dòng nào hoàn chỉnh: chờ lần đọc sau

            var content = Encoding.UTF8.GetString(buffer, start, Math.Max(0, end - start));
            return new ReadResult(true, content, offset + end, size, truncated);
        }

        private static string ResolveRoot()
        {
            var env = Environment.GetEnvironmentVariable("JOB_LOG_DIR");
            if (!string.IsNullOrWhiteSpace(env)) return Path.GetFullPath(env.Trim());

            // Giống DotNetEnv.TraversePath: đi lên từ thư mục hiện tại tới nơi có file .env
            var dir = new DirectoryInfo(Directory.GetCurrentDirectory());
            while (dir is not null)
            {
                if (File.Exists(Path.Combine(dir.FullName, ".env"))) return Path.Combine(dir.FullName, "job-logs");
                dir = dir.Parent;
            }
            return Path.Combine(Directory.GetCurrentDirectory(), "job-logs");
        }
    }
}
