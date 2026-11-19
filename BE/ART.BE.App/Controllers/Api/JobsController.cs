using ART.BE.App.Base;
using ART.BE.BL.Base;
using ART.BE.BL.JobContext.DTOs;
using ART.BE.BL.JobContext.Entities;
using ART.BE.BL.JobContext.Requests;
using ART.BE.BL.JobContext.Services;
using ART.BE.IL.BackgroundJob;
using ART.BE.BL.IdentityContext.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Threading.Tasks;

namespace ART.BE.App.Controllers.Api
{
    [Route("api/[controller]")]
    [ApiController]
    public class JobsController : BaseCRUDController<Job, JobDto, JobSearchRequest, JobCreateRequest, JobUpdateRequest>
    {
        private readonly IJobService _jobService;

        public JobsController(
            ILoggerFactory loggerFactory, 
            IJobService jobService) : base(loggerFactory, jobService)
        {
            _jobService = jobService;
        }

        /// <summary>Danh sách worker để chọn khi tạo job (do runner khai báo lúc chạy)</summary>
        [HttpGet("workers")]
        public async Task<IActionResult> GetWorkers()
        {
            return Ok(await _jobService.GetWorkersAsync());
        }

        [HttpPost("start")]
        public async Task<IActionResult> StartJob([FromBody] JobStartRequest request)
        {
            var res = await _jobService.StartJobsAsync(request);
            return Ok(new { Message = $"Đã gửi yêu cầu bắt đầu, thành công {res}, thất bại {request.JobIds.Count - res}" });
        }

        [HttpPost("kill")]
        public async Task<IActionResult> KillJob([FromBody] JobKillRequest request)
        {
            var res = await _jobService.KillJobsAsync(request);
            return Ok(new { Message = $"Đã gửi yêu cầu hủy, thành công {res}, thất bại {request.JobIds.Count - res}" });
        }

        /// Lịch sử các lần chạy của một job
        [HttpPost("{id:guid}/runs")]
        public async Task<IActionResult> GetRuns(Guid id, [FromBody] JobRunPagingRequest request)
        {
            var res = await _jobService.GetRunsAsync(id, request);
            return Ok(res);
        }

        /// Đọc log một lần chạy; offset &lt; 0 = đọc phần cuối, các lần sau gửi lại nextOffset để đọc nối tiếp
        [HttpGet("runs/{runId:guid}/log")]
        public async Task<IActionResult> GetRunLog(Guid runId, [FromQuery] long offset = -1)
        {
            var res = await _jobService.ReadRunLogAsync(runId, offset);
            return Ok(res);
        }

        /// Kiểm tra biểu thức cron và cho xem trước các lần chạy kế tiếp (không lưu gì)
        [HttpPost("cron-preview")]
        public IActionResult CronPreview([FromBody] CronPreviewRequest request)
        {
            var cron = request.Cron?.Trim();
            if (string.IsNullOrEmpty(cron))
                return Ok(new { valid = true, timeZone = CronHelper.ZoneName, next = new List<DateTime>() });

            try
            {
                var next = CronHelper.GetNextUtcList(cron, DateTime.UtcNow, Math.Clamp(request.Count, 1, 10));
                return Ok(new { valid = true, timeZone = CronHelper.ZoneName, next });
            }
            catch (Cronos.CronFormatException ex)
            {
                return Ok(new { valid = false, timeZone = CronHelper.ZoneName, error = ex.Message, next = new List<DateTime>() });
            }
        }

        [HttpPost("check-status")]
        public async Task<IActionResult> GetStatus([FromBody] JobCheckStatusRequest request)
        {
            var res = await _jobService.CheckStatusAsync(request);
            return Ok(res);
        }
    }
}
