using ART.BE.BL.JobContext.Worker;
using ART.BE.IL.BackgroundJob;
using System.Text.Json;

namespace ART.BE.JobRunner.Workers
{
    /// <summary>Tham số chung của các worker dọn dẹp: keep (thời gian giữ) và dryRun (chạy thử)</summary>
    public sealed record CleanupOptions(TimeSpan Keep, string KeepText, bool DryRun)
    {
        public static readonly TimeSpan MinKeep = TimeSpan.FromMinutes(5);

        public static IReadOnlyList<WorkerParam> Params(string defaultKeep) =>
        [
            new WorkerParam("keep", "Thời gian giữ", WorkerParamType.Duration, Required: true, Default: defaultKeep,
                Help: "Dữ liệu cũ hơn mức này sẽ bị xóa (tối thiểu 5 phút)."),
            new WorkerParam("dryRun", "Chạy thử (chỉ đếm, không xóa)", WorkerParamType.Bool, Default: "false")
        ];

        /// <summary>Đọc payload {"keep":"30d","dryRun":false}; thiếu keep thì dùng mặc định, sai định dạng thì báo lỗi rõ ràng</summary>
        public static CleanupOptions Read(string? payload, TimeSpan defaultKeep)
        {
            var keep = defaultKeep;
            var keepText = WorkerDuration.Format(defaultKeep);
            var dryRun = false;

            if (!string.IsNullOrWhiteSpace(payload))
            {
                JsonDocument doc;
                try { doc = JsonDocument.Parse(payload); }
                catch (JsonException) { throw new InvalidOperationException("Tham số của worker không phải JSON hợp lệ"); }

                using (doc)
                {
                    var root = doc.RootElement;
                    if (root.ValueKind == JsonValueKind.Object)
                    {
                        if (root.TryGetProperty("keep", out var k) && k.ValueKind != JsonValueKind.Null)
                        {
                            var text = k.ValueKind == JsonValueKind.String ? k.GetString() : k.ToString();
                            if (!WorkerDuration.TryParse(text, out keep))
                                throw new InvalidOperationException($"Thời gian giữ '{text}' không hợp lệ. Ví dụ đúng: 90m, 12h, 7d, 1d12h");
                            keepText = text!.Trim();
                        }
                        if (root.TryGetProperty("dryRun", out var d))
                            dryRun = d.ValueKind == JsonValueKind.True ||
                                     (d.ValueKind == JsonValueKind.String && string.Equals(d.GetString(), "true", StringComparison.OrdinalIgnoreCase));
                    }
                }
            }

            if (keep < MinKeep)
                throw new InvalidOperationException($"Thời gian giữ tối thiểu là 5 phút (đang đặt {keepText}). Đây là chốt chặn tránh xóa nhầm dữ liệu mới.");

            return new CleanupOptions(keep, keepText, dryRun);
        }
    }

    /// <summary>Xóa file log của các run đã bị dọn: file cục bộ và object trên S3 (nếu bật). Lỗi chỉ ghi cảnh báo, không làm hỏng việc dọn.</summary>
    public static class RunLogFiles
    {
        public static async Task DeleteAsync(IEnumerable<string?> logPaths, Action<string> warn, CancellationToken ct)
        {
            var paths = logPaths.Where(p => !string.IsNullOrWhiteSpace(p)).Select(p => p!).Distinct().ToList();
            if (paths.Count == 0) return;

            foreach (var path in paths)
            {
                try
                {
                    var full = JobLogStore.ResolveFullPath(path);
                    if (full is not null && File.Exists(full)) File.Delete(full);
                }
                catch (Exception ex) { warn($"Không xóa được file log {path}: {ex.Message}"); }
            }

            if (!S3LogStorage.Enabled) return;
            try { await S3LogStorage.DeleteAsync(paths, ct); }
            catch (OperationCanceledException) { throw; }
            catch (Exception ex) { warn($"Không xóa được {paths.Count} object log trên S3: {ex.Message}"); }
        }
    }
}
