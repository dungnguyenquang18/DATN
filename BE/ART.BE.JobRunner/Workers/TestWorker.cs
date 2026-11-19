using ART.BE.BL.JobContext.Worker;
using ART.BE.IL.BackgroundJob.Worker;
using System.Text.Json;

namespace ART.BE.JobRunner.Workers
{
    public class TestWorker : IWorker
    {
        public string Name => nameof(TestWorker);
        public string DisplayName => "Worker thử nghiệm";
        public string? Description => "Chạy lần lượt các bước, mỗi bước 1 giây và báo tiến độ. Dùng để kiểm thử hệ thống tác vụ nền.";

        public IReadOnlyList<WorkerParam> Parameters =>
        [
            new WorkerParam("steps", "Số bước", WorkerParamType.Number, Default: "100", Min: 1, Max: 3600,
                Help: "Mỗi bước mất 1 giây")
        ];

        public async Task RunAsync(RunContext context, CancellationToken ct)
        {
            var steps = ReadSteps(context.Payload);
            context.Reporter.Log($"TestWorker bắt đầu: {steps} bước, mỗi bước 1 giây");

            for (int i = 1; i <= steps; i++)
            {
                ct.ThrowIfCancellationRequested();

                await context.Reporter.ReportAsync(
                    $"Đang xử lý {i}/{steps}",
                    new Dictionary<string, double> { ["done"] = i, ["percent"] = Math.Round(i * 100.0 / steps, 1) });

                Console.WriteLine($"Đang xử lý {i}/{steps}");

                await Task.Delay(TimeSpan.FromSeconds(1), ct);
            }
        }

        // payload: {"steps": 100}; thiếu hoặc sai thì dùng mặc định 100
        private static int ReadSteps(string? payload)
        {
            const int fallback = 100;
            if (string.IsNullOrWhiteSpace(payload)) return fallback;
            try
            {
                using var doc = JsonDocument.Parse(payload);
                if (doc.RootElement.ValueKind == JsonValueKind.Object &&
                    doc.RootElement.TryGetProperty("steps", out var v) &&
                    v.TryGetInt32(out var n) && n > 0)
                    return Math.Min(n, 3600);
            }
            catch (JsonException) { }
            return fallback;
        }
    }
}
