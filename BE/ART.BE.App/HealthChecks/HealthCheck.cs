using ART.BE.DL;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using StackExchange.Redis;

namespace ART.BE.App.HealthChecks
{
    /// <summary>GET /health: kiểm tra kết nối Postgres và Redis (dùng cho Docker healthcheck / load balancer)</summary>
    public class HealthCheck(AppDbContext db, IConnectionMultiplexer redis) : IHealthCheck
    {
        public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken ct = default)
        {
            var data = new Dictionary<string, object>();
            try
            {
                data["postgres"] = await db.Database.CanConnectAsync(ct) ? "ok" : "down";
            }
            catch (Exception ex) { data["postgres"] = "down: " + ex.Message; }

            try
            {
                await redis.GetDatabase().PingAsync();
                data["redis"] = "ok";
            }
            catch (Exception ex) { data["redis"] = "down: " + ex.Message; }

            var healthy = data.Values.All(v => (string)v == "ok");
            return healthy
                ? HealthCheckResult.Healthy("ok", data)
                : HealthCheckResult.Unhealthy("Phụ thuộc không sẵn sàng", data: data);
        }
    }
}
