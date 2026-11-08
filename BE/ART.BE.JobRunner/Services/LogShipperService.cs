using ART.BE.IL.BackgroundJob;
using System.Text.RegularExpressions;

namespace ART.BE.JobRunner.Services
{
    /// <summary>
    /// Đẩy log hệ thống của runner (logs/app-*.log) lên MinIO để màn quản lý log của App xem được log của mọi runner.
    /// Mỗi 60 giây chỉ upload file nào đã thay đổi (log 3 ngày gần nhất); mỗi ngày xóa bản trên MinIO quá hạn
    /// (LOG_REMOTE_RETENTION_DAYS, mặc định 30). Không bật MinIO thì dịch vụ không làm gì. Lỗi chỉ ghi cảnh báo.
    /// </summary>
    public class LogShipperService(HostAgent agent, ILogger<LogShipperService> logger) : BackgroundService
    {
        private static readonly TimeSpan Interval = TimeSpan.FromSeconds(60);
        private readonly Dictionary<string, string> _shipped = [];
        private DateTime _lastCleanup = DateTime.MinValue;

        private static string Dir => Path.Combine(Directory.GetCurrentDirectory(), "logs");

        private string Source => Regex.Replace(agent.Name, @"[^A-Za-z0-9_.\-]", "-");

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            if (!S3LogStorage.Enabled)
            {
                logger.LogInformation("Chưa cấu hình MinIO: không đẩy log hệ thống của runner lên kho lưu trữ");
                return;
            }

            try
            {
                while (!stoppingToken.IsCancellationRequested)
                {
                    await ShipAsync(stoppingToken);
                    await Task.Delay(Interval, stoppingToken);
                }
            }
            catch (OperationCanceledException) { }

            // Lần cuối khi runner dừng, để log lúc tắt cũng được lưu
            try { await ShipAsync(CancellationToken.None); } catch { }
        }

        private async Task ShipAsync(CancellationToken ct)
        {
            try
            {
                if (!Directory.Exists(Dir)) return;
                var since = DateTime.UtcNow.AddDays(-3);

                foreach (var file in Directory.EnumerateFiles(Dir, "app-*.log"))
                {
                    var info = new FileInfo(file);
                    if (info.LastWriteTimeUtc < since) continue;

                    var sig = $"{info.Length}:{info.LastWriteTimeUtc.Ticks}";
                    if (_shipped.TryGetValue(info.Name, out var last) && last == sig) continue;

                    // Sao chép sang file tạm (Serilog đang ghi nên mở chia sẻ) rồi mới upload để không đọc nửa chừng
                    var temp = Path.Combine(Path.GetTempPath(), $"runner-log-{Guid.NewGuid():N}.tmp");
                    try
                    {
                        using (var src = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                        using (var dst = File.Create(temp))
                            await src.CopyToAsync(dst, ct);

                        await S3LogStorage.PutSystemFileAsync($"{Source}/{info.Name}", temp, ct);
                        _shipped[info.Name] = sig;
                    }
                    finally { try { File.Delete(temp); } catch { } }
                }

                if ((DateTime.UtcNow - _lastCleanup).TotalHours >= 24)
                {
                    _lastCleanup = DateTime.UtcNow;
                    await CleanupRemoteAsync(ct);
                }
            }
            catch (OperationCanceledException) { throw; }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Không đẩy được log hệ thống của runner lên MinIO");
            }
        }

        private async Task CleanupRemoteAsync(CancellationToken ct)
        {
            var days = int.TryParse(Environment.GetEnvironmentVariable("LOG_REMOTE_RETENTION_DAYS"), out var d) && d > 0 ? d : 30;
            var cutoff = DateTime.UtcNow.AddDays(-days);
            var old = (await S3LogStorage.ListSystemFilesAsync(Source, ct))
                .Where(o => o.LastModifiedUtc < cutoff).Select(o => $"{Source}/{o.Name}").ToList();
            if (old.Count > 0)
            {
                await S3LogStorage.DeleteSystemAsync(old, ct);
                logger.LogInformation("Đã xóa {Count} file log runner quá {Days} ngày trên MinIO", old.Count, days);
            }
        }
    }
}
