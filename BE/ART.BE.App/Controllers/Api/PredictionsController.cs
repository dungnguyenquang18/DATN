using ART.BE.App.Base;
using Microsoft.AspNetCore.Mvc;
using ART.BE.BL.InferenceContext.Services;

namespace ART.BE.App.Controllers.Api
{
    [Route("api/[controller]")]
    [ApiController]
    public class PredictionsController : BaseApiController
    {
        private readonly IPredictionQueryService _query;

        public PredictionsController(ILoggerFactory loggerFactory, IPredictionQueryService query) : base(loggerFactory)
        {
            _query = query;
        }

        /// <summary>Chi tiết một dự báo kèm danh sách nguyên nhân (mẫu log xếp hạng theo Ct)</summary>
        [HttpGet("{id:guid}")]
        public async Task<IActionResult> Get(Guid id) => Ok(await _query.GetPredictionAsync(id));
    }
}
