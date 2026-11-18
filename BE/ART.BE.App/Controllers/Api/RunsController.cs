using ART.BE.App.Base;
using Microsoft.AspNetCore.Mvc;
using ART.BE.BL.InferenceContext.Services;

namespace ART.BE.App.Controllers.Api
{
    [Route("api/[controller]")]
    [ApiController]
    public class RunsController : BaseApiController
    {
        private readonly IPredictionQueryService _query;

        public RunsController(ILoggerFactory loggerFactory, IPredictionQueryService query) : base(loggerFactory)
        {
            _query = query;
        }

        /// <summary>Chu kỳ suy luận hoàn thành gần nhất (null nếu chưa có)</summary>
        [HttpGet("latest")]
        public async Task<IActionResult> GetLatest() => Ok(await _query.GetLatestRunAsync());
    }
}
