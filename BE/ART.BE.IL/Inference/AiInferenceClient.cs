using ART.BE.BL.InferenceContext.Services;
using System.Net.Http.Json;
using System.Text.Json.Serialization;

namespace ART.BE.IL.Inference
{
    /// <summary>Gọi POST /forward của dịch vụ suy luận (header x-api-key)</summary>
    public sealed class AiInferenceClient : IAiInferenceClient
    {
        private readonly Lazy<HttpClient> _http;

        public AiInferenceClient(InferenceOptions options)
        {
            // Tạo HttpClient khi gọi lần đầu: thiếu cấu hình chỉ làm lỗi chu kỳ suy luận, không làm sập cả runner/app lúc khởi động
            _http = new Lazy<HttpClient>(() =>
            {
                if (string.IsNullOrWhiteSpace(options.BaseUrl))
                    throw new InvalidOperationException("Chưa cấu hình AI_SERVER_URL");

                var http = new HttpClient
                {
                    BaseAddress = new Uri(options.BaseUrl.TrimEnd('/') + "/"),
                    Timeout = TimeSpan.FromSeconds(options.TimeoutSeconds)
                };
                if (!string.IsNullOrEmpty(options.ApiKey))
                    http.DefaultRequestHeaders.Add("x-api-key", options.ApiKey);
                return http;
            }, LazyThreadSafetyMode.PublicationOnly);
        }

        public async Task<IReadOnlyList<double[]>> ForwardAsync(IReadOnlyList<AiForwardItem> items, CancellationToken ct)
        {
            if (items.Count == 0) return [];

            var body = new ForwardRequest
            {
                InputIds = items.Select(i => i.InputIds).ToList(),
                DeviceIds = items.Select(i => i.DeviceIds).ToList()
            };

            using var res = await _http.Value.PostAsJsonAsync("forward", body, ct);
            if (!res.IsSuccessStatusCode)
            {
                var text = await res.Content.ReadAsStringAsync(ct);
                throw new InvalidOperationException($"AI server trả về {(int)res.StatusCode}: {Truncate(text, 300)}");
            }

            var payload = await res.Content.ReadFromJsonAsync<ForwardResponse>(cancellationToken: ct)
                ?? throw new InvalidOperationException("AI server trả về nội dung rỗng");
            if (payload.Logits.Count != items.Count)
                throw new InvalidOperationException($"AI server trả {payload.Logits.Count} kết quả cho {items.Count} chuỗi");
            return payload.Logits;
        }

        public async Task<AiServerInfo> GetInfoAsync(CancellationToken ct)
        {
            using var res = await _http.Value.GetAsync("health", ct);
            if (!res.IsSuccessStatusCode)
                throw new InvalidOperationException($"AI server /health trả về {(int)res.StatusCode}");
            var h = await res.Content.ReadFromJsonAsync<HealthResponse>(cancellationToken: ct)
                ?? throw new InvalidOperationException("AI server /health trả về nội dung rỗng");
            // Bản AI server cũ chỉ trả {"status":"ok"}: coi như đã nạp, không có thông tin để đối chiếu
            return new AiServerInfo(h.ModelLoaded ?? h.Status == "ok", h.ModelFile, h.VocabSize);
        }

        private static string Truncate(string s, int max) => s.Length <= max ? s : s[..max];

        private sealed class ForwardRequest
        {
            [JsonPropertyName("input_ids")] public List<IReadOnlyList<int>> InputIds { get; set; } = [];
            [JsonPropertyName("device_ids")] public List<IReadOnlyList<int>> DeviceIds { get; set; } = [];
        }

        private sealed class HealthResponse
        {
            [JsonPropertyName("status")] public string? Status { get; set; }
            [JsonPropertyName("model_loaded")] public bool? ModelLoaded { get; set; }
            [JsonPropertyName("model_file")] public string? ModelFile { get; set; }
            [JsonPropertyName("vocab_size")] public int? VocabSize { get; set; }
        }

        private sealed class ForwardResponse
        {
            [JsonPropertyName("logits")] public List<double[]> Logits { get; set; } = [];
        }
    }
}
