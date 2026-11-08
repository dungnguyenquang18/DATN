using ART.BE.BL.JobContext.Entities;
using ART.BE.BL.JobContext.Enums;
using ART.BE.BL.JobContext.Worker;
using ART.BE.DL;
using ART.BE.IL.BackgroundJob;
using ART.BE.IL.BackgroundJob.Worker;
using Microsoft.EntityFrameworkCore;
using System.Text.RegularExpressions;

namespace ART.BE.JobRunner.Workers
{
    /// <summary>
    /// Dọn file log cục bộ còn sót lại trong thư mục log của máy này (thường do upload lên S3 lỗi hoặc chưa bật S3).
    /// Chỉ dọn thư mục của runner đang chạy worker này; không đụng file của run đang hoạt động.
    /// </summary>
    public class LocalLogCleanupWorker(AppDbContext db) : IWorker
    {
        private static readonly Regex RunFile = new(@"^run-(\d+)\.log$", RegexOptions.Compiled | RegexOptions.IgnoreCase);

        public string Name => nameof(LocalLogCleanupWorker);
        public string DisplayName => "Dọn file log cục bộ";
        public string? Description => "Xóa file log còn sót lại trong thư mục log của runner (không đụng run đang chạy).";
        public IReadOnlyList<WorkerParam> Parameters => CleanupOptions.Params("7d");

        public async Task RunAsync(RunContext context, CancellationToken ct)
        {
            var opt = CleanupOptions.Read(context.Payload, TimeSpan.FromDays(7));
            var root = JobLogStore.Root;
            context.Reporter.Log($"Thư mục log: {root}; giữ {opt.KeepText}{(opt.DryRun ? " [CHẠY THỬ]" : "")}");
            if (!Directory.Exists(root))
            {
                context.Reporter.Log("Thư mục log chưa tồn tại, không có gì để dọn");
                return;
            }

            var cutoff = DateTime.UtcNow - opt.Keep;
            var activeIds = (await db.Set<JobRun>().AsNoTracking()
                .Where(r => r.Status == JobRunStatus.Queued || r.Status == JobRunStatus.Running || r.Status == JobRunStatus.Cancelling)
                .Select(r => r.Id).ToListAsync(ct)).ToHashSet();

            int scanned = 0, removed = 0, skippedActive = 0;
            long bytes = 0;

            foreach (var file in Directory.EnumerateFiles(root, "*.log", SearchOption.AllDirectories))
            {
                ct.ThrowIfCancellationRequested();
                scanned++;

                var info = new FileInfo(file);
                if (info.LastWriteTimeUtc >= cutoff) continue;

                var m = RunFile.Match(info.Name);
                if (m.Success && long.TryParse(m.Groups[1].Value, out var runId) && activeIds.Contains(runId))
                {
                    skippedActive++;
                    continue;
                }

                bytes += info.Length;
                removed++;
                if (!opt.DryRun)
                {
                    try { info.Delete(); }
                    catch (Exception ex) { context.Reporter.Log($"Không xóa được {info.Name}: {ex.Message}"); removed--; bytes -= info.Length; }
                }

                if (removed % 200 == 0)
                    await context.Reporter.ReportAsync($"Đã duyệt {scanned} file, xóa {removed}");
            }

            // Xóa các thư mục ngày đã rỗng (không đụng thư mục gốc)
            if (!opt.DryRun)
            {
                foreach (var dir in Directory.EnumerateDirectories(root))
                {
                    try { if (!Directory.EnumerateFileSystemEntries(dir).Any()) Directory.Delete(dir); }
                    catch { /* đang có tiến trình khác dùng: bỏ qua */ }
                }
            }

            context.Reporter.Log($"Hoàn tất: duyệt {scanned} file, {(opt.DryRun ? "sẽ xóa" : "đã xóa")} {removed} file ({bytes / 1024.0 / 1024.0:F2} MB)" +
                                 (skippedActive > 0 ? $", bỏ qua {skippedActive} file của run đang chạy" : ""));
        }
    }
}
