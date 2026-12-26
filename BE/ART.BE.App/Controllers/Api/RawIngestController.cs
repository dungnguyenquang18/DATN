using ART.BE.App.Base;
using ART.BE.BL.DeviceContext.Services;
using ART.BE.BL.InferenceContext.Services;
using ART.BE.BL.ModelContext.Services;
using ART.BE.Shared.Exceptions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ART.BE.App.Controllers.Api
{
    /// <summary>
    /// Nhận log thô cho nguồn chưa gán mã khái niệm. AI server gán mã theo từ điển đi kèm mô hình đang kích hoạt, sau đó lưu
    /// giống POST /api/ingest/logs. Log không hợp với mô hình vẫn được nhận: mẫu lạ thành [UNK], dự báo chỉ kém chính xác hơn.
    /// Tách khỏi IngestController để luồng gửi mã khái niệm không phụ thuộc AI server.
    /// </summary>
    [Route("api/ingest/raw")]
    [ApiController]
    [AllowAnonymous]
    public class RawIngestController(ILoggerFactory loggerFactory, IDeviceApiKeyService keys, ILogEventStore store,
        IModelVersionService models, IAiInferenceClient ai) : BaseApiController(loggerFactory)
    {
        public const int MaxMessageLength = 8000;
        private const int UnkId = 1;
        private static readonly TimeSpan MaxAge = TimeSpan.FromHours(2);
        private static readonly TimeSpan MaxFuture = TimeSpan.FromMinutes(5);

        public class RawEvent
        {
            public DateTime Ts { get; set; }
            public string? Message { get; set; }

            /// <summary>Mức syslog 0-7, bỏ trống nếu không biết</summary>
            public int? Severity { get; set; }
        }

        public class RawIngestRequest
        {
            public List<RawEvent> Events { get; set; } = new();
        }

        [HttpPost]
        public async Task<IActionResult> Logs([FromBody] RawIngestRequest request,
            [FromHeader(Name = "X-Api-Key")] string? apiKey, CancellationToken ct)
        {
            var device = await keys.AuthenticateAsync(apiKey) ?? throw CustomException.Unauthorized();
            if (!store.IsConfigured) throw CustomException.BadRequest("Hệ thống chưa cấu hình MongoDB (MONGO_CONNECTION)");
            if (request?.Events == null || request.Events.Count == 0) throw CustomException.BadRequest("Danh sách sự kiện trống");
            if (request.Events.Count > IngestController.MaxEventsPerRequest)
                throw CustomException.BadRequest($"Tối đa {IngestController.MaxEventsPerRequest} sự kiện mỗi lần gửi");

            var model = await models.GetActiveModelKeyAsync();

            var now = DateTime.UtcNow;
            var valid = new List<(DateTime Ts, RawLogMessage Log)>(request.Events.Count);
            foreach (var e in request.Events)
            {
                var ts = e.Ts.Kind == DateTimeKind.Unspecified ? DateTime.SpecifyKind(e.Ts, DateTimeKind.Utc) : e.Ts.ToUniversalTime();
                if (string.IsNullOrWhiteSpace(e.Message) || ts < now - MaxAge || ts > now + MaxFuture) continue;
                var text = e.Message.Length <= MaxMessageLength ? e.Message : e.Message[..MaxMessageLength];
                valid.Add((ts, new RawLogMessage(text, e.Severity is >= 0 and <= 7 ? e.Severity : null)));
            }

            IReadOnlyList<int> concepts;
            try
            {
                concepts = model == null
                    ? Enumerable.Repeat(UnkId, valid.Count).ToList()
                    : await ai.ParseLogsAsync(model, valid.Select(v => v.Log).ToList(), ct);
            }
            catch (AiServerException ex) when (ex.StatusCode is >= 400 and < 500 and not 429)
            {
                throw CustomException.BadRequest("AI server: " + ex.Message);
            }
            catch (AiServerException ex)
            {
                // Lỗi tạm thời: chưa lưu gì, bên gửi giữ lại lô này và gửi lại sau
                _logger.LogWarning(ex, "Chưa gán được mã cho log thô");
                return StatusCode(StatusCodes.Status503ServiceUnavailable, new { userMsg = "AI server tạm thời không phản hồi, hãy gửi lại sau" });
            }

            var events = valid.Select((v, i) => new LogEvent(v.Ts, concepts[i])).OrderBy(e => e.TsUtc).ToList();
            var count = events.Count == 0 ? 0 : await store.AppendAsync(device.DeviceId, events, ct);
            return Ok(new { accepted = count, rejected = request.Events.Count - valid.Count, unk = concepts.Count(c => c == UnkId), monitored = device.IsMonitored });
        }
    }
}
