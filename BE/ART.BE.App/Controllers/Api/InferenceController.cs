using ART.BE.App.Base;
using Microsoft.AspNetCore.Mvc;
using ART.BE.BL.InferenceContext.Services;

namespace ART.BE.App.Controllers.Api
{
    [Route("api/[controller]")]
    [ApiController]
    public class InferenceController : BaseApiController
    {
        private readonly IInferenceService _inference;

        public InferenceController(ILoggerFactory loggerFactory, IInferenceService inference) : base(loggerFactory)
        {
            _inference = inference;
        }

        /// <summary>Chạy tay một chu kỳ suy luận (để thử). windowEnd bỏ trống: dùng cửa sổ log mới nhất.</summary>
        [HttpPost("run")]
        public async Task<IActionResult> Run([FromQuery] DateTime? windowEnd, CancellationToken ct)
            => Ok(await _inference.RunCycleAsync(windowEnd, null, ct));
    }
}
