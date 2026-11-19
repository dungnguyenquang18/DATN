using ART.BE.App.Base;
using Microsoft.AspNetCore.Mvc;
using ART.BE.BL.InferenceContext.Services;

namespace ART.BE.App.Controllers.Api
{
    [Route("api/[controller]")]
    [ApiController]
    public class AlertsController : BaseApiController
    {
        private readonly IPredictionQueryService _query;

        public AlertsController(ILoggerFactory loggerFactory, IPredictionQueryService query) : base(loggerFactory)
        {
            _query = query;
        }

        /// <summary>
        /// Chu kỳ gần nhất, hoặc chu kỳ chỉ định (runId), xác suất giảm dần.
        /// onlyAlerts=true (mặc định) chỉ trả thiết bị bị cảnh báo, false trả mọi thiết bị có dự báo; search lọc theo hostname hoặc IP.
        /// </summary>
        [HttpGet]
        public async Task<IActionResult> Get([FromQuery] Guid? runId, [FromQuery] bool onlyAlerts = true, [FromQuery] string? search = null)
            => Ok(await _query.GetAlertsAsync(runId, onlyAlerts, search));
    }
}
