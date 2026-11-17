using ART.BE.App.Base;
using Microsoft.AspNetCore.Mvc;
using ART.BE.BL.ModelContext.DTOs;
using ART.BE.BL.ModelContext.Requests;
using ART.BE.BL.ModelContext.Services;

namespace ART.BE.App.Controllers.Api
{
    [Route("api/[controller]")]
    [ApiController]
    public class ModelsController : BaseApiController
    {
        private readonly IModelVersionService _models;

        public ModelsController(ILoggerFactory loggerFactory, IModelVersionService models) : base(loggerFactory)
        {
            _models = models;
        }

        [HttpGet]
        public async Task<IActionResult> GetAll([FromQuery] ModelVersionSearchRequest request)
            => Ok(await _models.GetPagingAsync<ModelVersionSearchRequest, ModelVersionDto>(request));

        /// <summary>Đăng ký phiên bản mô hình mới (chưa kích hoạt)</summary>
        [HttpPost]
        public async Task<IActionResult> Create([FromBody] ModelVersionCreateRequest request)
            => Ok(await _models.CreateAsync(request));

        /// <summary>Kích hoạt một phiên bản, các phiên bản khác bị tắt</summary>
        [HttpPost("{id:guid}/activate")]
        public async Task<IActionResult> Activate(Guid id)
            => Ok(await _models.ActivateAsync(id));
    }
}
