using ART.BE.BL.InferenceContext.Services;
using System.IO.Compression;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace ART.BE.IL.Inference
{
    /// <summary>Gọi dịch vụ suy luận: POST /forward và nhóm API quản lý mô hình /models (header x-api-key)</summary>
    public sealed class AiInferenceClient : IAiInferenceClient
    {
        private readonly Lazy<HttpClient> _http;

        public bool IsConfigured { get; }

        public AiInferenceClient(InferenceOptions options) : this(options, null) { }

        internal AiInferenceClient(InferenceOptions options, HttpMessageHandler? handler)
        {
            IsConfigured = !string.IsNullOrWhiteSpace(options.BaseUrl);

            // Tạo HttpClient khi gọi lần đầu: thiếu cấu hình chỉ làm lỗi chu kỳ suy luận, không làm sập cả runner/app lúc khởi động
            _http = new Lazy<HttpClient>(() =>
            {
                if (string.IsNullOrWhiteSpace(options.BaseUrl))
                    throw new InvalidOperationException("Chưa cấu hình AI_SERVER_URL");

                var http = handler == null ? new HttpClient() : new HttpClient(handler, disposeHandler: false);
                http.BaseAddress = new Uri(options.BaseUrl.TrimEnd('/') + "/");
                http.Timeout = TimeSpan.FromSeconds(options.TimeoutSeconds);
                if (!string.IsNullOrEmpty(options.ApiKey))
                    http.DefaultRequestHeaders.Add("x-api-key", options.ApiKey);
                return http;
            }, LazyThreadSafetyMode.PublicationOnly);
        }

        public async Task<IReadOnlyList<double[]>> ForwardAsync(IReadOnlyList<AiForwardItem> items, CancellationToken ct, string? expectedModel = null)
        {
            if (items.Count == 0) return [];

            var body = new ForwardRequest
            {
                InputIds = items.Select(i => i.InputIds).ToList(),
                DeviceIds = items.Select(i => i.DeviceIds).ToList(),
                Model = expectedModel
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
            => ToInfo(await SendAsync<HealthResponse>(HttpMethod.Get, "health", ct));

        public async Task<IReadOnlyList<AiModelInfo>> ListModelsAsync(CancellationToken ct)
        {
            var res = await SendAsync<ModelListResponse>(HttpMethod.Get, "models", ct);
            return res.Models.Select(ToModelInfo).ToList();
        }

        public async Task<AiModelInfo> UploadModelAsync(string name, IReadOnlyList<ModelUploadFile> files, CancellationToken ct)
        {
            // Gói qua tệp tạm vì trọng số có thể hàng chục MB; tệp tự xóa khi đóng
            await using var zip = new FileStream(Path.GetTempFileName(), FileMode.Create, FileAccess.ReadWrite, FileShare.None, 81920, FileOptions.DeleteOnClose);
            using (var archive = new ZipArchive(zip, ZipArchiveMode.Create, leaveOpen: true))
                foreach (var file in files)
                {
                    await using var entry = archive.CreateEntry(file.Name, CompressionLevel.Fastest).Open();
                    await file.Content.CopyToAsync(entry, ct);
                }
            zip.Position = 0;
            var body = new StreamContent(zip);
            body.Headers.ContentType = new MediaTypeHeaderValue("application/zip");
            return ToModelInfo(await SendAsync<ModelItem>(HttpMethod.Put, $"models/{Uri.EscapeDataString(name)}", ct, body));
        }

        public Task CheckModelAsync(string name, CancellationToken ct)
            => SendAsync<JsonElement>(HttpMethod.Post, $"models/{Uri.EscapeDataString(name)}/check", ct);

        public async Task<AiServerInfo> LoadModelAsync(string name, CancellationToken ct)
            => ToInfo(await SendAsync<HealthResponse>(HttpMethod.Post, $"models/{Uri.EscapeDataString(name)}/load", ct));

        public async Task<IReadOnlyDictionary<int, double>> GetConceptStatsAsync(string name, CancellationToken ct)
        {
            var raw = await SendAsync<Dictionary<string, double>>(HttpMethod.Get, $"models/{Uri.EscapeDataString(name)}/concept-stats", ct);
            return raw.Where(kv => int.TryParse(kv.Key, out _)).ToDictionary(kv => int.Parse(kv.Key), kv => Math.Clamp(kv.Value, 0, 1));
        }

        public async Task<IReadOnlyList<int>> ParseLogsAsync(string name, IReadOnlyList<RawLogMessage> messages, CancellationToken ct)
        {
            if (messages.Count == 0) return [];
            var body = JsonContent.Create(new { messages = messages.Select(m => new { message = m.Message, severity = m.Severity }) });
            var res = await SendAsync<ParseResponse>(HttpMethod.Post, $"models/{Uri.EscapeDataString(name)}/parse", ct, body);
            if (res.Concepts.Count != messages.Count)
                throw new AiServerException($"AI server trả {res.Concepts.Count} mã cho {messages.Count} dòng log");
            return res.Concepts;
        }

        private async Task<T> SendAsync<T>(HttpMethod method, string path, CancellationToken ct, HttpContent? content = null)
        {
            try
            {
                using var req = new HttpRequestMessage(method, path) { Content = content };
                using var res = await _http.Value.SendAsync(req, ct);
                if (!res.IsSuccessStatusCode)
                    throw new AiServerException(ReadError(await res.Content.ReadAsStringAsync(ct), (int)res.StatusCode), (int)res.StatusCode);
                return await res.Content.ReadFromJsonAsync<T>(cancellationToken: ct)
                    ?? throw new AiServerException($"AI server trả về nội dung rỗng ({path})");
            }
            catch (HttpRequestException ex)
            {
                throw new AiServerException("Không kết nối được AI server: " + ex.Message, null, ex);
            }
            catch (TaskCanceledException ex) when (!ct.IsCancellationRequested)
            {
                throw new AiServerException("AI server không phản hồi trong thời gian chờ", null, ex);
            }
            catch (JsonException ex)
            {
                throw new AiServerException($"AI server trả về dữ liệu không đọc được ({path})", null, ex);
            }
        }

        /// <summary>FastAPI trả lỗi dạng {"detail": "..."}; proxy có thể trả HTML nên chỉ lấy detail khi đúng dạng</summary>
        private static string ReadError(string body, int status)
        {
            try
            {
                using var doc = JsonDocument.Parse(body);
                if (doc.RootElement.ValueKind == JsonValueKind.Object && doc.RootElement.TryGetProperty("detail", out var d)
                    && d.ValueKind == JsonValueKind.String)
                    return Truncate(d.GetString()!, 500);
            }
            catch (JsonException) { }
            if (status == 413) return "Tệp quá lớn so với giới hạn của proxy trước AI server (nginx client_max_body_size)";
            return $"AI server trả về lỗi {status}";
        }

        private static AiServerInfo ToInfo(HealthResponse h)
            // Bản AI server cũ chỉ trả {"status":"ok"}: coi như đã nạp, không có thông tin để đối chiếu
            => new(h.ModelLoaded ?? h.Status == "ok", h.ModelFile, h.VocabSize, h.ModelName, h.Sha256, h.Registry ?? false);

        private static AiModelInfo ToModelInfo(ModelItem m) => new(m.Name, m.Type, m.ModelFile, m.Sha256, m.VocabSize, m.HasConceptStats,
            m.DictionaryVersion, m.Description, m.RecommendedThreshold, ReadMetrics(m.Metrics), m.Error);

        private static Dictionary<string, double?> ReadMetrics(Dictionary<string, JsonElement>? metrics)
            => (metrics ?? []).ToDictionary(kv => kv.Key,
                kv => kv.Value.ValueKind == JsonValueKind.Number ? kv.Value.GetDouble() : (double?)null);

        private static string Truncate(string s, int max) => s.Length <= max ? s : s[..max];

        private sealed class ForwardRequest
        {
            [JsonPropertyName("input_ids")] public List<IReadOnlyList<int>> InputIds { get; set; } = [];
            [JsonPropertyName("device_ids")] public List<IReadOnlyList<int>> DeviceIds { get; set; } = [];

            [JsonPropertyName("model")]
            [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
            public string? Model { get; set; }
        }

        private sealed class HealthResponse
        {
            [JsonPropertyName("status")] public string? Status { get; set; }
            [JsonPropertyName("model_loaded")] public bool? ModelLoaded { get; set; }
            [JsonPropertyName("model_file")] public string? ModelFile { get; set; }
            [JsonPropertyName("vocab_size")] public int? VocabSize { get; set; }
            [JsonPropertyName("model_name")] public string? ModelName { get; set; }
            [JsonPropertyName("model_sha256")] public string? Sha256 { get; set; }
            [JsonPropertyName("registry")] public bool? Registry { get; set; }
        }

        private sealed class ForwardResponse
        {
            [JsonPropertyName("logits")] public List<double[]> Logits { get; set; } = [];
        }

        private sealed class ParseResponse
        {
            [JsonPropertyName("concepts")] public List<int> Concepts { get; set; } = [];
        }

        private sealed class ModelListResponse
        {
            [JsonPropertyName("models")] public List<ModelItem> Models { get; set; } = [];
        }

        private sealed class ModelItem
        {
            [JsonPropertyName("name")] public string Name { get; set; } = string.Empty;
            [JsonPropertyName("type")] public string? Type { get; set; }
            [JsonPropertyName("model_file")] public string? ModelFile { get; set; }
            [JsonPropertyName("sha256")] public string? Sha256 { get; set; }
            [JsonPropertyName("vocab_size")] public int? VocabSize { get; set; }
            [JsonPropertyName("has_concept_stats")] public bool HasConceptStats { get; set; }
            [JsonPropertyName("dictionary_version")] public string? DictionaryVersion { get; set; }
            [JsonPropertyName("description")] public string? Description { get; set; }
            [JsonPropertyName("recommended_threshold")] public double? RecommendedThreshold { get; set; }
            [JsonPropertyName("metrics")] public Dictionary<string, JsonElement>? Metrics { get; set; }
            [JsonPropertyName("error")] public string? Error { get; set; }
        }
    }
}
