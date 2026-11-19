using ART.BE.App.Base;
using Microsoft.AspNetCore.Mvc;
using ART.BE.BL.InferenceContext.Services;

namespace ART.BE.App.Controllers.Api
{
    [Route("api/data-quality")]
    [ApiController]
    public class DataQualityController : BaseApiController
    {
        private readonly IPredictionQueryService _query;

        public DataQualityController(ILoggerFactory loggerFactory, IPredictionQueryService query) : base(loggerFactory)
        {
            _query = query;
        }

        /// <summary>Chỉ số chất lượng dữ liệu theo chu kỳ trong khoảng thời gian (UTC)</summary>
        [HttpGet]
        public async Task<IActionResult> Get([FromQuery] DateTime? from, [FromQuery] DateTime? to)
            => Ok(await _query.GetQualityAsync(from, to));

        /// <summary>Chất lượng dữ liệu theo từng thiết bị trong một chu kỳ</summary>
        [HttpGet("{runId:guid}/devices")]
        public async Task<IActionResult> GetDevices(Guid runId) => Ok(await _query.GetDeviceQualityAsync(runId));
    }
}
