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
    public class HealthCheck(AppDbContext db, IConnectionMultiplexer redis, InferenceOptions inference, ART.BE.BL.DeviceContext.Services.ILogEventStore logStore) : IHealthCheck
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

            // MongoDB (kho log realtime): chưa cấu hình thì bỏ qua; lỗi => Degraded (ingest và suy luận sẽ hỏng nhưng App vẫn sống)
            var mongoOk = true;
            if (!logStore.IsConfigured)
            {
                data["mongo"] = "not configured";
            }
            else
            {
                try
                {
                    using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                    cts.CancelAfter(TimeSpan.FromSeconds(3));
                    await logStore.PingAsync(cts.Token);
                    data["mongo"] = "ok";
                }
                catch (Exception ex)
                {
                    mongoOk = false;
                    data["mongo"] = "down: " + ex.Message;
                }
            }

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
            if (aiOk && mongoOk) return HealthCheckResult.Healthy("ok", data);
            var down = new List<string>();
            if (!aiOk) down.Add("AI server");
            if (!mongoOk) down.Add("MongoDB");
            return HealthCheckResult.Degraded($"{string.Join(", ", down)} không sẵn sàng", data: data);
        }
    }
}
