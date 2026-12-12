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

        public async Task<IReadOnlyList<IReadOnlyList<AiCauseToken>>> RootCauseAsync(IReadOnlyList<AiForwardItem> items, int topK, CancellationToken ct)
        {
            if (items.Count == 0) return [];

            var body = new RootCauseRequest
            {
                InputIds = items.Select(i => i.InputIds).ToList(),
                DeviceIds = items.Select(i => i.DeviceIds).ToList(),
                TopK = topK
            };

            using var res = await _http.Value.PostAsJsonAsync("rootcause", body, ct);
            if (!res.IsSuccessStatusCode)
            {
                var text = await res.Content.ReadAsStringAsync(ct);
                throw new InvalidOperationException($"AI server (rootcause) trả về {(int)res.StatusCode}: {Truncate(text, 300)}");
            }

            var payload = await res.Content.ReadFromJsonAsync<RootCauseResponse>(cancellationToken: ct)
                ?? throw new InvalidOperationException("AI server (rootcause) trả về nội dung rỗng");
            if (payload.Results.Count != items.Count)
                throw new InvalidOperationException($"AI server trả {payload.Results.Count} kết quả nguyên nhân cho {items.Count} chuỗi");

            return payload.Results
                .Select(r => (IReadOnlyList<AiCauseToken>)r.TopTokens
                    .Select(t => new AiCauseToken(t.TokenId, t.Count, t.TotalAttn)).ToList())
                .ToList();
        }

        private static string Truncate(string s, int max) => s.Length <= max ? s : s[..max];

        private sealed class ForwardRequest
        {
            [JsonPropertyName("input_ids")] public List<IReadOnlyList<int>> InputIds { get; set; } = [];
            [JsonPropertyName("device_ids")] public List<IReadOnlyList<int>> DeviceIds { get; set; } = [];
        }

        private sealed class RootCauseRequest
        {
            [JsonPropertyName("input_ids")] public List<IReadOnlyList<int>> InputIds { get; set; } = [];
            [JsonPropertyName("device_ids")] public List<IReadOnlyList<int>> DeviceIds { get; set; } = [];
            [JsonPropertyName("top_k")] public int TopK { get; set; }
            [JsonPropertyName("rank_by")] public string RankBy { get; set; } = "attn";
            [JsonPropertyName("exclude_special_tokens")] public bool ExcludeSpecialTokens { get; set; } = true;
        }

        private sealed class RootCauseResponse
        {
            [JsonPropertyName("results")] public List<RootCauseResult> Results { get; set; } = [];
        }

        private sealed class RootCauseResult
        {
            [JsonPropertyName("top_tokens")] public List<RootCauseTokenDto> TopTokens { get; set; } = [];
        }

        private sealed class RootCauseTokenDto
        {
            [JsonPropertyName("token_id")] public int TokenId { get; set; }
            [JsonPropertyName("count")] public int Count { get; set; }
            [JsonPropertyName("total_attn")] public double TotalAttn { get; set; }
        }

        private sealed class ForwardResponse
        {
            [JsonPropertyName("logits")] public List<double[]> Logits { get; set; } = [];
        }
    }
}
