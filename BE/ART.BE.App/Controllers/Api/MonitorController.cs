using ART.BE.App.Base;
using ART.BE.BL.DeviceContext.Entities;
using ART.BE.BL.DeviceContext.Services;
using ART.BE.BL.InferenceContext.Services;
using ART.BE.DL;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ART.BE.App.Controllers.Api
{
    /// <summary>Số liệu cho trang theo dõi luồng dữ liệu (dữ liệu vào MongoDB và chu kỳ suy luận gần nhất).</summary>
    [Route("api/monitor")]
    [ApiController]
    public class MonitorController(ILoggerFactory loggerFactory, ILogEventStore store, IPredictionQueryService predictions, AppDbContext db)
        : BaseApiController(loggerFactory)
    {
        /// <summary>Thống kê dữ liệu đang chảy vào: số sự kiện theo 1/5/15 phút và thiết bị đang gửi.</summary>
        [HttpGet("ingest")]
        public async Task<IActionResult> Ingest(CancellationToken ct)
        {
            var stats = await store.GetStatsAsync(ct);
            var ids = stats.Devices.Select(d => d.DeviceId).ToList();
            var names = await db.Set<Device>().AsNoTracking().Where(d => ids.Contains(d.Id))
                .ToDictionaryAsync(d => d.Id, d => new { d.Ip, d.Hostname }, ct);
            return Ok(new
            {
                stats.Configured, stats.Total, stats.Last1Min, stats.Last5Min, stats.Last15Min, stats.LatestEventUtc,
                serverTimeUtc = DateTime.UtcNow,
                devices = stats.Devices.Select(d => new
                {
                    d.DeviceId, ip = names.GetValueOrDefault(d.DeviceId)?.Ip, hostname = names.GetValueOrDefault(d.DeviceId)?.Hostname,
                    d.Events15Min, d.LastEventUtc
                })
            });
        }

        /// <summary>Chu kỳ suy luận gần nhất cùng số thiết bị.</summary>
        [HttpGet("overview")]
        public async Task<IActionResult> Overview()
        {
            var latest = await predictions.GetLatestRunAsync();
            var total = await db.Set<Device>().CountAsync();
            var monitored = await db.Set<Device>().CountAsync(d => d.IsMonitored);
            return Ok(new { latestRun = latest, devices = total, monitored, serverTimeUtc = DateTime.UtcNow });
        }
    }
}
