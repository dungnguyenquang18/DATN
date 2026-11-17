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

        /// <summary>Cảnh báo của chu kỳ gần nhất, hoặc của chu kỳ chỉ định (runId), xác suất giảm dần</summary>
        [HttpGet]
        public async Task<IActionResult> Get([FromQuery] Guid? runId) => Ok(await _query.GetAlertsAsync(runId));
    }
}
