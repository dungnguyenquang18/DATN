using ART.BE.App.Base;
using Microsoft.AspNetCore.Mvc;
using ART.BE.BL.InferenceContext.Services;
using ART.BE.BL.ModelContext.DTOs;
using ART.BE.BL.ModelContext.Requests;
using ART.BE.BL.ModelContext.Services;

namespace ART.BE.App.Controllers.Api
{
    [Route("api/[controller]")]
    [ApiController]
    public class ModelsController : BaseApiController
    {
        private const long MaxUploadBytes = 300L << 20;
        private readonly IModelVersionService _models;

        public ModelsController(ILoggerFactory loggerFactory, IModelVersionService models) : base(loggerFactory)
        {
            _models = models;
        }

        [HttpGet]
        public async Task<IActionResult> GetAll([FromQuery] ModelVersionSearchRequest request)
            => Ok(await _models.GetPagingAsync<ModelVersionSearchRequest, ModelVersionDto>(request));

        /// <summary>Tình trạng AI server: mô hình đang chạy, các mô hình có sẵn, có khớp bản đang kích hoạt không</summary>
        [HttpGet("server")]
        public async Task<IActionResult> GetServerStatus(CancellationToken ct) => Ok(await _models.GetServerStatusAsync(ct));

        /// <summary>Lịch sử kích hoạt gần nhất</summary>
        [HttpGet("activations")]
        public async Task<IActionResult> GetActivations() => Ok(await _models.GetActivationsAsync());

        /// <summary>Đẩy tệp mô hình lên AI server; AI server nạp thử đạt mới lưu. Sau đó gọi POST /api/models để đăng ký.</summary>
        [HttpPost("upload")]
        [RequestSizeLimit(MaxUploadBytes)]
        [RequestFormLimits(MultipartBodyLengthLimit = MaxUploadBytes)]
        public async Task<IActionResult> Upload([FromForm] string? name, [FromForm] List<IFormFile> files, CancellationToken ct)
        {
            var items = files.Select(f => new ModelUploadFile(Path.GetFileName(f.FileName), f.OpenReadStream())).ToList();
            try { return Ok(await _models.UploadAsync(name, items, ct)); }
            finally { items.ForEach(i => i.Content.Dispose()); }
        }

        /// <summary>Đăng ký phiên bản mô hình mới (chưa kích hoạt)</summary>
        [HttpPost]
        public async Task<IActionResult> Create([FromBody] ModelVersionCreateRequest request)
        {
            var created = await _models.CreateAsync(request);
            return Ok(await _models.GetByIdAsync<ModelVersionDto>(created.GuidId));
        }

        /// <summary>Sửa tên, mô tả, chỉ số và ngưỡng khuyến nghị</summary>
        [HttpPut("{id:guid}")]
        public async Task<IActionResult> Update(Guid id, [FromBody] ModelVersionUpdateRequest request)
            => Ok(await _models.UpdateInfoAsync(id, request));

        /// <summary>Xóa bản chưa từng sử dụng</summary>
        [HttpDelete("{id:guid}")]
        public async Task<IActionResult> Delete(Guid id)
        {
            await _models.RemoveAsync(id);
            return NoContent();
        }

        /// <summary>Lưu trữ hoặc bỏ lưu trữ</summary>
        [HttpPost("{id:guid}/archive")]
        public async Task<IActionResult> Archive(Guid id, [FromBody] ModelArchiveRequest request)
            => Ok(await _models.SetArchivedAsync(id, request.IsArchived));

        /// <summary>Nạp thử trên AI server, không đổi bản đang phục vụ</summary>
        [HttpPost("{id:guid}/check")]
        public async Task<IActionResult> Check(Guid id, CancellationToken ct)
        {
            await _models.CheckAsync(id, ct);
            return NoContent();
        }

        /// <summary>Nạp mô hình trên AI server rồi kích hoạt; các phiên bản khác bị tắt</summary>
        [HttpPost("{id:guid}/activate")]
        public async Task<IActionResult> Activate(Guid id, CancellationToken ct)
            => Ok(await _models.ActivateAsync(id, ct));

        /// <summary>Quay về phiên bản chạy ngay trước đó</summary>
        [HttpPost("rollback")]
        public async Task<IActionResult> Rollback(CancellationToken ct) => Ok(await _models.RollbackAsync(ct));
    }
}
