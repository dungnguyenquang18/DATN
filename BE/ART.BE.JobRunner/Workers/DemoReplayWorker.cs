using ART.BE.BL.InferenceContext.Services;
using ART.BE.BL.JobContext.Worker;
using ART.BE.IL.BackgroundJob.Worker;

namespace ART.BE.JobRunner.Workers
{
    public class DemoReplayWorker(IDemoReplayService replay) : IWorker
    {
        public string Name => nameof(DemoReplayWorker);
        public string DisplayName => "Giả lập thiết bị gửi log (demo)";
        public string? Description => "Mỗi lần chạy ghi một cửa sổ log mới (thời điểm hiện tại) cho từng thiết bị, lấy nội dung lặp vòng từ dữ liệu lịch sử. Đặt cron */5 để giả lập log đến liên tục, rồi đặt InferenceWorker lệch 1 phút (1-59/5 * * * *).";
        public IReadOnlyList<WorkerParam> Parameters => [];

        public async Task RunAsync(RunContext context, CancellationToken ct)
        {
            var (inserted, end) = await replay.ReplayOnceAsync(null, null, context.Reporter.Log, ct);
            await context.Reporter.ReportAsync($"Đã ghi {inserted} cửa sổ log cho {end:O}",
                new Dictionary<string, double> { ["inserted"] = inserted, ["percent"] = 100 });
        }
    }
}
