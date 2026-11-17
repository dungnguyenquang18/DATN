using ART.BE.DL;
using ART.BE.IL.Inference;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using StackExchange.Redis;

namespace ART.BE.App.HealthChecks
{
    /// <summary>
    /// GET /health và GET /api/health: kiểm tra Postgres, Redis (bắt buộc) và AI server (tùy chọn).
    /// Postgres/Redis lỗi => 503 (Unhealthy). AI server lỗi => vẫn 200 nhưng trạng thái Degraded,
    /// để Docker/CD không coi cả hệ thống là chết khi chỉ dịch vụ suy luận tạm dừng.
    /// </summary>
    public class HealthCheck(AppDbContext db, IConnectionMultiplexer redis, InferenceOptions inference) : IHealthCheck
    {
        private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(3) };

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

            var required = data.Values.All(v => (string)v == "ok");

            // AI server: GET {AI_SERVER_URL}/health. Chưa cấu hình thì bỏ qua, không tính là lỗi.
            var aiOk = true;
            if (string.IsNullOrWhiteSpace(inference.BaseUrl))
            {
                data["aiServer"] = "not configured";
            }
            else
            {
                try
                {
                    using var res = await Http.GetAsync(inference.BaseUrl.TrimEnd('/') + "/health", ct);
                    aiOk = res.IsSuccessStatusCode;
                    data["aiServer"] = aiOk ? "ok" : $"down: HTTP {(int)res.StatusCode}";
                }
                catch (Exception ex)
                {
                    aiOk = false;
                    data["aiServer"] = "down: " + ex.Message;
                }
            }

            if (!required) return HealthCheckResult.Unhealthy("Phụ thuộc bắt buộc không sẵn sàng", data: data);
            return aiOk
                ? HealthCheckResult.Healthy("ok", data)
                : HealthCheckResult.Degraded("AI server không sẵn sàng", data: data);
        }
    }
}
