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

        /// <summary>Danh sách chu kỳ suy luận (mới nhất trước); lọc theo khoảng thời gian (UTC) và trạng thái Running/Done/Failed</summary>
        [HttpGet]
        public async Task<IActionResult> GetAll([FromQuery] DateTime? from, [FromQuery] DateTime? to, [FromQuery] string? status,
            [FromQuery] int pageIndex = 1, [FromQuery] int pageSize = 50)
            => Ok(await _query.GetRunsAsync(from, to, status, pageIndex, pageSize));

        /// <summary>Chu kỳ suy luận hoàn thành gần nhất (null nếu chưa có)</summary>
        [HttpGet("latest")]
        public async Task<IActionResult> GetLatest() => Ok(await _query.GetLatestRunAsync());
    }
}
