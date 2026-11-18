using ART.BE.BL.InferenceContext.DTOs;
using ART.BE.BL.InferenceContext.Services;
using ART.BE.BL.JobContext.Worker;
using ART.BE.IL.BackgroundJob.Worker;
using System.Globalization;
using System.Text.Json;

namespace ART.BE.JobRunner.Workers
{
    public class InferenceWorker(IInferenceService inference, IMonitorPublisher monitor) : IWorker
    {
        public string Name => nameof(InferenceWorker);
        public string DisplayName => "Suy luận dự báo sự cố";
        public string? Description => "Chạy một chu kỳ suy luận: đọc cửa sổ log mới nhất của các thiết bị đang giám sát, gọi AI server, ghi dự báo và cảnh báo. Đặt lịch cron mỗi 5 phút để chạy định kỳ.";

        public IReadOnlyList<WorkerParam> Parameters =>
        [
            new WorkerParam("windowEnd", "Thời điểm kết thúc cửa sổ (UTC)", WorkerParamType.String,
                Help: "Định dạng ISO, ví dụ 2025-12-01T05:30:00Z. Bỏ trống: lấy cửa sổ log mới nhất đang có.")
        ];

        public async Task RunAsync(RunContext context, CancellationToken ct)
        {
            var windowEnd = ReadWindowEnd(context.Payload);
            context.Reporter.Log(windowEnd.HasValue
                ? $"Bắt đầu chu kỳ suy luận, cửa sổ kết thúc {windowEnd:O}"
                : "Bắt đầu chu kỳ suy luận, dùng cửa sổ log mới nhất");

            InferenceRunResultDto result;
            try
            {
                result = await inference.RunCycleAsync(windowEnd, context.Reporter.Log, ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                await monitor.PublishFailedAsync(windowEnd, ex.Message);
                throw;
            }
            if (!result.Skipped) await monitor.PublishRunAsync(result);

            await context.Reporter.ReportAsync(
                result.Skipped ? "Chu kỳ đã hoàn thành trước đó" : $"Xong: {result.Predicted} dự báo, {result.Alerts} cảnh báo",
                new Dictionary<string, double>
                {
                    ["predicted"] = result.Predicted,
                    ["alerts"] = result.Alerts,
                    ["missingLog"] = result.MissingLog,
                    ["percent"] = 100
                });
        }

        private static DateTime? ReadWindowEnd(string? payload)
        {
            if (string.IsNullOrWhiteSpace(payload)) return null;
            try
            {
                using var doc = JsonDocument.Parse(payload);
                if (doc.RootElement.ValueKind == JsonValueKind.Object &&
                    doc.RootElement.TryGetProperty("windowEnd", out var v) &&
                    v.ValueKind == JsonValueKind.String &&
                    DateTime.TryParse(v.GetString(), CultureInfo.InvariantCulture,
                        DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var d))
                    return d;
            }
            catch (JsonException) { }
            return null;
        }
    }
}
