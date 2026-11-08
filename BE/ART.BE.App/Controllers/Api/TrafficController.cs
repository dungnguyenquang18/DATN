using ART.BE.App.Base;
using ART.BE.BL.SystemContext.DTOs;
using ART.BE.BL.SystemContext.Services;
using Microsoft.AspNetCore.Mvc;

namespace ART.BE.App.Controllers.Api
{
    [Route("api/[controller]")]
    [ApiController]
    public class TrafficController(ILoggerFactory loggerFactory, ITrafficAdminService traffic) : BaseApiController(loggerFactory)
    {
        private string? ClientIp() =>
            HttpContext.Connection.RemoteIpAddress is { } a ? (a.IsIPv4MappedToIPv6 ? a.MapToIPv4() : a).ToString() : null;

        /// <summary>
        /// Lưu lượng theo IP trong khoảng (24h | 7d | 30d): lượt truy cập, request, số lần bị chặn/giới hạn.
        /// Không gồm IP đang bị chặn (xem ở tab Chặn). Có tìm kiếm và phân trang.
        /// </summary>
        [HttpGet("top-ips")]
        public async Task<IActionResult> GetTopIps([FromQuery] string range = "24h", [FromQuery] string? q = null,
            [FromQuery] int pageIndex = 1, [FromQuery] int pageSize = 20)
            => Ok(await traffic.GetTopIpsAsync(range, q, pageIndex, pageSize, ClientIp()));

        /// <summary>Lưu lượng theo đường dẫn (số id/GUID gộp thành {id}) trong khoảng, có tìm kiếm và phân trang</summary>
        [HttpGet("top-paths")]
        public async Task<IActionResult> GetTopPaths([FromQuery] string range = "24h", [FromQuery] string? q = null,
            [FromQuery] int pageIndex = 1, [FromQuery] int pageSize = 20)
            => Ok(await traffic.GetTopPathsAsync(range, q, pageIndex, pageSize));

        /// <summary>IP đang bị chặn (chưa hết hạn), có tìm kiếm theo IP/lý do và phân trang</summary>
        [HttpGet("blocked")]
        public async Task<IActionResult> GetBlocked([FromQuery] string? q = null, [FromQuery] int pageIndex = 1, [FromQuery] int pageSize = 20)
            => Ok(await traffic.GetBlockedAsync(q, pageIndex, pageSize));

        public class BlockRequest
        {
            public string Ip { get; set; } = "";
            public string? Reason { get; set; }
            /// <summary>Số phút chặn; bỏ trống hoặc 0 = vĩnh viễn</summary>
            public int? Minutes { get; set; }
        }

        [HttpPost("blocked")]
        public async Task<IActionResult> Block([FromBody] BlockRequest request)
        {
            await traffic.BlockAsync(request.Ip, request.Reason, request.Minutes, ClientIp());
            return Ok();
        }

        [HttpDelete("blocked/{id:guid}")]
        public async Task<IActionResult> Unblock(Guid id)
        {
            await traffic.UnblockAsync(id);
            return Ok();
        }

        [HttpGet("config")]
        public async Task<IActionResult> GetConfig() => Ok(await traffic.GetConfigAsync(ClientIp()));

        public class ConfigRequest
        {
            public bool TrackingEnabled { get; set; } = true;
            public int RatePerMin { get; set; }
            public int AutoBlockMinutes { get; set; }
            public string? Whitelist { get; set; }
        }

        [HttpPut("config")]
        public async Task<IActionResult> UpdateConfig([FromBody] ConfigRequest request)
        {
            await traffic.UpdateConfigAsync(new TrafficConfigUpdate(request.TrackingEnabled, request.RatePerMin, request.AutoBlockMinutes, request.Whitelist));
            return Ok();
        }
    }
}
