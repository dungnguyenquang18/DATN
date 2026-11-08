using ART.BE.App.Base;
using ART.BE.BL.SystemContext.Services;
using Microsoft.AspNetCore.Mvc;

namespace ART.BE.App.Controllers.Api
{
    [Route("api/[controller]")]
    [ApiController]
    public class DashboardController(ILoggerFactory loggerFactory, IDashboardService dashboard) : BaseApiController(loggerFactory)
    {
        /// <summary>Chỉ số tức thời: máy chủ đang chạy, ping các host cấu hình trong Settings (PING_TARGETS, gồm Postgres và Redis)</summary>
        [HttpGet("system")]
        public async Task<IActionResult> GetSystem() => Ok(await dashboard.GetSystemAsync());

        /// <summary>Số lượng: request và lỗi 5xx trong khoảng (24h | 7d | 30d), tổng người dùng, số tác vụ đang chạy</summary>
        [HttpGet("counts")]
        public async Task<IActionResult> GetCounts([FromQuery] string range = "24h", [FromQuery] int tz = 0)
            => Ok(await dashboard.GetCountsAsync(range, tz));

        /// <summary>Biểu đồ lượt truy cập theo giờ (24h) / ngày (7d, 30d) / tháng (12m) và top 5 IP</summary>
        [HttpGet("traffic")]
        public async Task<IActionResult> GetTraffic([FromQuery] string range = "24h", [FromQuery] int tz = 0)
            => Ok(await dashboard.GetTrafficAsync(range, tz));
    }
}
