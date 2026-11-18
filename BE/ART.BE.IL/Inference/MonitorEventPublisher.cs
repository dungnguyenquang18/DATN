using System.Text.Json;
using ART.BE.BL.DeviceContext.Entities;
using ART.BE.BL.InferenceContext.DTOs;
using ART.BE.BL.InferenceContext.Entities;
using ART.BE.BL.InferenceContext.Services;
using ART.BE.DL;
using Microsoft.EntityFrameworkCore;
using StackExchange.Redis;

namespace ART.BE.IL.Inference
{
    /// <summary>Kênh Redis và tên sự kiện SignalR của dashboard giám sát.</summary>
    public static class MonitorKeys
    {
        public const string Channel = "monitor:run";
    }

    /// <summary>Payload gửi xuống dashboard. Type: "RunCompleted" hoặc "RunFailed".</summary>
    public sealed record MonitorEvent(
        string Type, Guid? RunId, DateTime? WindowEndUtc, bool Skipped, int Devices, int Predicted, int Alerts, int MissingLog,
        string? Error, DateTime AtUtc, List<MonitorAlert> TopAlerts);

    public sealed record MonitorAlert(Guid PredictionId, string Hostname, string Ip, double PCombined, bool IsAlert);

    public sealed class MonitorEventPublisher(AppDbContext db, IConnectionMultiplexer redis) : IMonitorPublisher
    {
        private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

        public async Task PublishRunAsync(InferenceRunResultDto r)
        {
            var run = await db.Set<InferenceRun>().AsNoTracking().Where(x => x.GuidId == r.RunId).Select(x => x.Id).FirstOrDefaultAsync();
            var top = run == 0 ? new List<MonitorAlert>() : await (
                from p in db.Set<Prediction>().AsNoTracking()
                join d in db.Set<Device>().AsNoTracking() on p.DeviceId equals d.Id
                where p.RunId == run
                orderby p.PCombined descending
                select new MonitorAlert(p.GuidId, d.Hostname, d.Ip, p.PCombined, p.IsAlert)).Take(Math.Max(10, r.Alerts)).ToListAsync();

            await SendAsync(new MonitorEvent("RunCompleted", r.RunId, r.WindowEndUtc, r.Skipped, r.MonitoredDevices, r.Predicted,
                r.Alerts, r.MissingLog, null, DateTime.UtcNow, top));
        }

        public Task PublishFailedAsync(DateTime? windowEndUtc, string error)
            => SendAsync(new MonitorEvent("RunFailed", null, windowEndUtc, false, 0, 0, 0, 0, error, DateTime.UtcNow, new()));

        // Lỗi Redis không được làm hỏng chu kỳ suy luận
        private async Task SendAsync(MonitorEvent e)
        {
            try { await redis.GetSubscriber().PublishAsync(RedisChannel.Literal(MonitorKeys.Channel), JsonSerializer.Serialize(e, Json)); }
            catch { /* bỏ qua */ }
        }
    }
}
