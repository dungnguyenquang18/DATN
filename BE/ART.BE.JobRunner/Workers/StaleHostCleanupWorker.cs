using ART.BE.BL.JobContext.Entities;
using ART.BE.BL.JobContext.Enums;
using ART.BE.BL.JobContext.Worker;
using ART.BE.DL;
using ART.BE.IL.BackgroundJob.Worker;
using Microsoft.EntityFrameworkCore;

namespace ART.BE.JobRunner.Workers
{
    /// <summary>
    /// Xóa các host runner đã Tắt hoặc Mất kết nối quá lâu (không còn nhịp tim). Runner khởi động lại sẽ tự đăng ký lại.
    /// </summary>
    public class StaleHostCleanupWorker(AppDbContext db) : IWorker
    {
        public string Name => nameof(StaleHostCleanupWorker);
        public string DisplayName => "Dọn host runner không còn hoạt động";
        public string? Description => "Xóa host đã Tắt hoặc Mất kết nối quá lâu. Host đang chạy không bao giờ bị xóa.";
        public IReadOnlyList<WorkerParam> Parameters => CleanupOptions.Params("30d");

        public async Task RunAsync(RunContext context, CancellationToken ct)
        {
            var opt = CleanupOptions.Read(context.Payload, TimeSpan.FromDays(30));
            var cutoff = DateTime.UtcNow - opt.Keep;
            context.Reporter.Log($"Dọn host không có nhịp tim từ trước {cutoff:yyyy-MM-dd HH:mm:ss} UTC (giữ {opt.KeepText}){(opt.DryRun ? " [CHẠY THỬ]" : "")}");

            var stale = db.Set<JobRunnerHost>().Where(h =>
                (h.Status == JobRunnerHostStatus.Disabled || h.Status == JobRunnerHostStatus.LostConnect) &&
                (h.LastPingAt ?? h.LastModifiedAt) < cutoff);

            var names = await stale.Select(h => h.Name).ToListAsync(ct);
            context.Reporter.Log($"Có {names.Count} host quá hạn" + (names.Count > 0 ? ": " + string.Join(", ", names) : ""));
            if (names.Count == 0 || opt.DryRun) return;

            var deleted = await stale.ExecuteDeleteAsync(ct);
            context.Reporter.Log($"Đã xóa {deleted} host");
        }
    }
}
