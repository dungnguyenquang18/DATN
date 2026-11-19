using ART.BE.App.Base;
using ART.BE.BL.JobContext.DTOs;
using ART.BE.BL.JobContext.Entities;
using ART.BE.BL.JobContext.Enums;
using ART.BE.BL.JobContext.Requests;
using ART.BE.BL.JobContext.Services;
using ART.BE.BL.IdentityContext.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ART.BE.App.Controllers.Api
{
    [Route("api/[controller]")]
    [ApiController]
    public class JobRunnerHostsController : BaseCRUDController<JobRunnerHost, JobRunnerHostDto, JobRunnerHostSearchRequest, JobRunnerHostCreateRequest, JobRunnerHostUpdateRequest>
    {
        private readonly IJobRunnerHostService _hostService;
        private readonly IHostMetricsStore _metricsStore;

        public JobRunnerHostsController(
            ILoggerFactory loggerFactory,
            IJobRunnerHostService hostService,
            IHostMetricsStore metricsStore) : base(loggerFactory, hostService)
        {
            _hostService = hostService;
            _metricsStore = metricsStore;
        }

        /// <summary>Thông số máy (CPU, RAM, ổ đĩa) của các host còn nhịp tim, key là tên host</summary>
        [HttpGet("metrics")]
        public async Task<IActionResult> GetMetrics()
        {
            return Ok(await _metricsStore.GetAllAsync());
        }

        [HttpPost("{id:guid}/toggle-status")]
        public async Task<IActionResult> ToggleStatus(Guid id)
        {
            var host = await _hostService.ToggleStatusAsync(id);
            return Ok(new
            {
                Status = host.Status.ToString(),
                Message = host.Status == JobRunnerHostStatus.Running ? "Đã bật host thành công" : "Đã tắt host thành công"
            });
        }
    }
}
