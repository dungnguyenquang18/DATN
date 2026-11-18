using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using System.Text.Json;

namespace ART.BE.App.HealthChecks
{
    /// <summary>Ghi kết quả health check dạng JSON: { status, durationMs, checks: { postgres, redis, aiServer } }</summary>
    public static class HealthResponseWriter
    {
        public static Task WriteAsync(HttpContext ctx, HealthReport report)
        {
            ctx.Response.ContentType = "application/json; charset=utf-8";
            var checks = report.Entries.Values
                .SelectMany(e => e.Data)
                .ToDictionary(kv => kv.Key, kv => kv.Value);
            var body = new
            {
                status = report.Status.ToString(),
                durationMs = (long)report.TotalDuration.TotalMilliseconds,
                checks
            };
            return ctx.Response.WriteAsync(JsonSerializer.Serialize(body));
        }
    }
}
