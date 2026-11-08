using ART.BE.App.Base;
using ART.BE.IL.SystemLogs;
using Microsoft.AspNetCore.Mvc;

namespace ART.BE.App.Controllers.Api
{
    /// <summary>Quản lý log hệ thống: log App, nhật ký thao tác (audit) và log của các runner (qua MinIO)</summary>
    [Route("api/[controller]")]
    [ApiController]
    public class LogsController : BaseApiController
    {
        private readonly SystemLogService _logs;

        public LogsController(ILoggerFactory loggerFactory, SystemLogService logs) : base(loggerFactory)
        {
            _logs = logs;
        }

        [HttpGet("sources")]
        public async Task<IActionResult> GetSources() => Ok(await _logs.GetSourcesAsync());

        [HttpGet("files")]
        public async Task<IActionResult> GetFiles([FromQuery] string source) => Ok(await _logs.ListFilesAsync(source));

        /// <summary>Đọc log: before = trang cũ hơn offset này, after = bản ghi mới hơn offset này (theo dõi trực tiếp)</summary>
        [HttpGet("read")]
        public async Task<IActionResult> Read([FromQuery] string source, [FromQuery] string file, [FromQuery] string? level,
            [FromQuery] string? q, [FromQuery] long? before, [FromQuery] long? after, [FromQuery] int take = 300, CancellationToken ct = default)
        {
            return Ok(await _logs.ReadAsync(source, file, level, q, before, after, take, ct));
        }

        /// <summary>Tìm file và vị trí đọc quanh một thời điểm UTC (dùng cho liên kết từ trang thống kê)</summary>
        [HttpGet("locate")]
        public async Task<IActionResult> Locate([FromQuery] string source, [FromQuery] DateTime at, CancellationToken ct = default)
        {
            return Ok(await _logs.LocateAsync(source, at, ct));
        }

        [HttpGet("download")]
        public async Task<IActionResult> Download([FromQuery] string source, [FromQuery] string file, CancellationToken ct = default)
        {
            var stream = await _logs.OpenDownloadAsync(source, file, ct);
            return File(stream, "text/plain; charset=utf-8", file);
        }

        [HttpDelete("files")]
        public async Task<IActionResult> DeleteFile([FromQuery] string source, [FromQuery] string file)
        {
            await _logs.DeleteFileAsync(source, file);
            return Ok();
        }

        public class CleanupRequest
        {
            public string Source { get; set; } = "";
            /// <summary>Xóa các file log có lần ghi cuối trước thời điểm này (UTC)</summary>
            public DateTime BeforeUtc { get; set; }
        }

        /// <summary>Xóa file log của một nguồn từ ngày được chọn trở về trước</summary>
        [HttpPost("cleanup")]
        public async Task<IActionResult> Cleanup([FromBody] CleanupRequest request)
        {
            var deleted = await _logs.DeleteOlderAsync(request.Source, request.BeforeUtc);
            return Ok(new { deleted });
        }

        [HttpGet("stats")]
        public async Task<IActionResult> GetStats() => Ok(await _logs.GetStatsAsync());
    }
}
