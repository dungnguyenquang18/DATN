using ART.BE.BL.JobContext.Entities;
using ART.BE.BL.JobContext.Enums;
using ART.BE.BL.JobContext.Worker;
using ART.BE.DL;
using ART.BE.IL.BackgroundJob.Worker;
using Microsoft.EntityFrameworkCore;

namespace ART.BE.JobRunner.Workers
{
    /// <summary>
    /// Xóa lịch sử các lần chạy đã kết thúc quá hạn (kèm file log). Bảng JobRuns phình nhanh nhất vì mỗi lần chạy là một dòng.
    /// Luôn giữ lần chạy mới nhất của mỗi tác vụ (để trang danh sách vẫn hiện trạng thái cuối) và không bao giờ đụng run đang hoạt động.
    /// </summary>
    public class JobRunCleanupWorker(AppDbContext db) : IWorker
    {
        private const int BATCH = 500;

        public string Name => nameof(JobRunCleanupWorker);
        public string DisplayName => "Dọn lịch sử các lần chạy";
        public string? Description => "Xóa các lần chạy đã kết thúc quá hạn cùng file log của chúng. Luôn giữ lần chạy mới nhất của mỗi tác vụ.";
        public IReadOnlyList<WorkerParam> Parameters => CleanupOptions.Params("30d");

        public async Task RunAsync(RunContext context, CancellationToken ct)
        {
            var opt = CleanupOptions.Read(context.Payload, TimeSpan.FromDays(30));
            var cutoff = DateTime.UtcNow - opt.Keep;
            context.Reporter.Log($"Dọn các lần chạy kết thúc trước {cutoff:yyyy-MM-dd HH:mm:ss} UTC (giữ {opt.KeepText}){(opt.DryRun ? " [CHẠY THỬ]" : "")}");

            IQueryable<JobRun> Expired() => db.Set<JobRun>().Where(r =>
                r.FinishedAtUtc != null && r.FinishedAtUtc < cutoff &&
                r.Status != JobRunStatus.Queued && r.Status != JobRunStatus.Running && r.Status != JobRunStatus.Cancelling &&
                // không phải lần chạy mới nhất của job
                db.Set<JobRun>().Any(n => n.JobId == r.JobId && n.Id > r.Id));

            var total = await Expired().CountAsync(ct);
            context.Reporter.Log($"Có {total} lần chạy quá hạn");
            if (total == 0 || opt.DryRun) return;

            long deleted = 0;
            while (true)
            {
                ct.ThrowIfCancellationRequested();
                var batch = await Expired().OrderBy(r => r.Id)
                    .Select(r => new { r.Id, r.LogPath }).Take(BATCH).ToListAsync(ct);
                if (batch.Count == 0) break;

                await RunLogFiles.DeleteAsync(batch.Select(b => b.LogPath), context.Reporter.Log, ct);

                var ids = batch.Select(b => b.Id).ToList();
                deleted += await db.Set<JobRun>().Where(r => ids.Contains(r.Id)).ExecuteDeleteAsync(ct);

                await context.Reporter.ReportAsync($"Đã xóa {deleted}/{total} lần chạy", new Dictionary<string, double>
                {
                    ["deleted"] = deleted,
                    ["percent"] = Math.Min(100, Math.Round(deleted * 100.0 / total, 1))
                });
            }

            context.Reporter.Log($"Hoàn tất: đã xóa {deleted} lần chạy");
        }
    }
}
