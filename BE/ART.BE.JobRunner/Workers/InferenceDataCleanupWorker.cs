using ART.BE.BL.DeviceContext.Entities;
using ART.BE.BL.InferenceContext.Entities;
using ART.BE.BL.JobContext.Worker;
using ART.BE.DL;
using ART.BE.IL.BackgroundJob.Worker;
using Microsoft.EntityFrameworkCore;

namespace ART.BE.JobRunner.Workers
{
    /// <summary>
    /// Xóa kết quả suy luận và bản sao cửa sổ log đã quá hạn. Các bảng này tăng đều mỗi 5 phút:
    /// mỗi chu kỳ thêm một InferenceRun, một Prediction cho mỗi thiết bị, và một LogWindow cho mỗi thiết bị có log.
    /// Xóa InferenceRun kéo theo Prediction, PredictionCause, DeviceQuality, RunQuality (cascade). Luôn giữ chu kỳ mới nhất.
    /// </summary>
    public class InferenceDataCleanupWorker(AppDbContext db) : IWorker
    {
        private const int BATCH = 500;

        public string Name => nameof(InferenceDataCleanupWorker);
        public string DisplayName => "Dọn dữ liệu suy luận cũ";
        public string? Description => "Xóa các chu kỳ suy luận (kèm dự báo, chất lượng dữ liệu) và bản sao cửa sổ log quá hạn. Luôn giữ chu kỳ mới nhất.";
        public IReadOnlyList<WorkerParam> Parameters => CleanupOptions.Params("30d");

        public async Task RunAsync(RunContext context, CancellationToken ct)
        {
            var opt = CleanupOptions.Read(context.Payload, TimeSpan.FromDays(30));
            var cutoff = DateTime.UtcNow - opt.Keep;
            context.Reporter.Log($"Dọn dữ liệu suy luận có cửa sổ kết thúc trước {cutoff:yyyy-MM-dd HH:mm:ss} UTC (giữ {opt.KeepText}){(opt.DryRun ? " [CHẠY THỬ]" : "")}");

            var latestRunEnd = await db.Set<InferenceRun>().MaxAsync(r => (DateTime?)r.WindowEndUtc, ct);

            IQueryable<InferenceRun> ExpiredRuns() => db.Set<InferenceRun>()
                .Where(r => r.WindowEndUtc < cutoff && r.WindowEndUtc != latestRunEnd);
            IQueryable<LogWindow> ExpiredWindows() => db.Set<LogWindow>().Where(w => w.WindowEndUtc < cutoff);

            var runs = await ExpiredRuns().CountAsync(ct);
            var windows = await ExpiredWindows().CountAsync(ct);
            context.Reporter.Log($"Có {runs} chu kỳ và {windows} cửa sổ log quá hạn");
            if (opt.DryRun || (runs == 0 && windows == 0)) return;

            long deletedRuns = 0, deletedWindows = 0;
            while (true)
            {
                ct.ThrowIfCancellationRequested();
                var ids = await ExpiredRuns().OrderBy(r => r.Id).Select(r => r.Id).Take(BATCH).ToListAsync(ct);
                if (ids.Count == 0) break;
                deletedRuns += await db.Set<InferenceRun>().Where(r => ids.Contains(r.Id)).ExecuteDeleteAsync(ct);
                await context.Reporter.ReportAsync($"Đã xóa {deletedRuns}/{runs} chu kỳ", new Dictionary<string, double>
                {
                    ["deletedRuns"] = deletedRuns,
                    ["percent"] = Math.Min(100, Math.Round(deletedRuns * 100.0 / Math.Max(1, runs + windows), 1))
                });
            }

            while (true)
            {
                ct.ThrowIfCancellationRequested();
                var ids = await ExpiredWindows().OrderBy(w => w.Id).Select(w => w.Id).Take(BATCH).ToListAsync(ct);
                if (ids.Count == 0) break;
                deletedWindows += await db.Set<LogWindow>().Where(w => ids.Contains(w.Id)).ExecuteDeleteAsync(ct);
                await context.Reporter.ReportAsync($"Đã xóa {deletedWindows}/{windows} cửa sổ log", new Dictionary<string, double>
                {
                    ["deletedWindows"] = deletedWindows,
                    ["percent"] = Math.Min(100, Math.Round((deletedRuns + deletedWindows) * 100.0 / Math.Max(1, runs + windows), 1))
                });
            }

            context.Reporter.Log($"Hoàn tất: đã xóa {deletedRuns} chu kỳ, {deletedWindows} cửa sổ log");
        }
    }
}
