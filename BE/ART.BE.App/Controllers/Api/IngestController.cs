using ART.BE.App.Base;
using ART.BE.BL.DeviceContext.Services;
using ART.BE.BL.ModelContext.Services;
using ART.BE.IL.Inference;
using ART.BE.Shared.Exceptions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Memory;

namespace ART.BE.App.Controllers.Api
{
    /// <summary>
    /// Nguồn dữ liệu (thiết bị/simulator) gửi log đã gán mã khái niệm lên hệ thống. Xác thực bằng header X-Api-Key, không dùng cookie/JWT.
    /// Bước xử lý: kiểm tra mốc thời gian, mã khái niệm ngoài từ điển được đổi về [UNK], rồi lưu vào MongoDB.
    /// </summary>
    [Route("api/ingest")]
    [ApiController]
    [AllowAnonymous]
    public class IngestController(ILoggerFactory loggerFactory, IDeviceApiKeyService keys, ILogEventStore store, InferenceOptions opt,
        IModelVersionService models, IMemoryCache cache)
        : BaseApiController(loggerFactory)
    {
        public const int MaxEventsPerRequest = 5000;
        private static readonly TimeSpan MaxAge = TimeSpan.FromHours(2);
        private static readonly TimeSpan MaxFuture = TimeSpan.FromMinutes(5);

        public class IngestEvent
        {
            public DateTime Ts { get; set; }
            public int Concept { get; set; }
        }

        public class IngestRequest
        {
            public List<IngestEvent> Events { get; set; } = new();
        }

        /// <summary>Gửi một lô sự kiện. Thiết bị được xác định từ khóa API, không khai trong nội dung.</summary>
        [HttpPost("logs")]
        public async Task<IActionResult> Logs([FromBody] IngestRequest request,
            [FromHeader(Name = "X-Api-Key")] string? apiKey, CancellationToken ct)
        {
            var device = await keys.AuthenticateAsync(apiKey) ?? throw CustomException.Unauthorized();
            if (!store.IsConfigured) throw CustomException.BadRequest("Hệ thống chưa cấu hình MongoDB (MONGO_CONNECTION)");
            if (request?.Events == null || request.Events.Count == 0) throw CustomException.BadRequest("Danh sách sự kiện trống");
            if (request.Events.Count > MaxEventsPerRequest) throw CustomException.BadRequest($"Tối đa {MaxEventsPerRequest} sự kiện mỗi lần gửi");

            var unkId = opt.UnkConceptId >= 0 ? opt.UnkConceptId : 1;
            var vocabSize = await GetVocabSizeAsync();
            var now = DateTime.UtcNow;
            var accepted = new List<LogEvent>(request.Events.Count);
            int rejected = 0, unk = 0;
            foreach (var e in request.Events)
            {
                var ts = e.Ts.Kind == DateTimeKind.Unspecified ? DateTime.SpecifyKind(e.Ts, DateTimeKind.Utc) : e.Ts.ToUniversalTime();
                if (e.Concept < 0 || ts < now - MaxAge || ts > now + MaxFuture) { rejected++; continue; }

                var concept = e.Concept;
                if (vocabSize > 0 && concept >= vocabSize) { concept = unkId; unk++; }
                else if (concept == unkId) unk++;
                accepted.Add(new LogEvent(ts, concept));
            }

            // Giữ thứ tự thời gian trong lô (client có thể gửi lệch thứ tự)
            accepted.Sort((a, b) => a.TsUtc.CompareTo(b.TsUtc));
            var count = await store.AppendAsync(device.DeviceId, accepted, ct);
            return Ok(new { accepted = count, rejected, unk, monitored = device.IsMonitored });
        }

        /// <summary>Kích thước từ điển của mô hình đang kích hoạt (nhớ 30 giây); chưa có thì dùng AI_VOCAB_SIZE</summary>
        private async Task<int> GetVocabSizeAsync()
        {
            var active = await cache.GetOrCreateAsync("ingest:active-concept-count", async e =>
            {
                e.AbsoluteExpirationRelativeToNow = TimeSpan.FromSeconds(30);
                return await models.GetActiveConceptCountAsync();
            });
            return active is > 0 ? active.Value : opt.VocabSize;
        }
    }
}
