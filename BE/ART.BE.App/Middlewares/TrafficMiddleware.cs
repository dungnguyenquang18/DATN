using ART.BE.IL.SystemLogs;
using ART.BE.IL.Traffic;
using System.Diagnostics;
using System.Security.Claims;

namespace ART.BE.App.Middlewares
{
    /// <summary>
    /// Đặt sau UseStaticFiles (file tĩnh không bị tính/giới hạn): chặn IP trong danh sách đen, giới hạn số request mỗi phút
    /// (vượt thì trả 429 và tự khóa IP nếu cấu hình), rồi ghi thống kê lượt truy cập cho request còn lại.
    /// IP trong danh sách trắng không bao giờ bị giới hạn. Redis hoặc DB lỗi: bỏ qua giới hạn thay vì chặn người dùng.
    /// </summary>
    public sealed class TrafficMiddleware(RequestDelegate next)
    {
        public async Task InvokeAsync(HttpContext ctx, TrafficConfigProvider configs, IpBlockService blocks, TrafficStats stats, LogConfigProvider logConfigs)
        {
            var path = ctx.Request.Path.Value ?? "/";
            if (path.StartsWith("/hubs", StringComparison.OrdinalIgnoreCase) ||
                path.StartsWith("/health", StringComparison.OrdinalIgnoreCase) ||
                path.StartsWith("/api/health", StringComparison.OrdinalIgnoreCase) ||
                path.StartsWith("/api/ingest", StringComparison.OrdinalIgnoreCase) ||  // thiết bị gửi log: xác thực bằng khóa API, không bị giới hạn theo IP
                path.StartsWith("/swagger", StringComparison.OrdinalIgnoreCase) ||
                TrafficStats.Classify(path) == null)
            {
                await next(ctx);
                return;
            }

            var addr = ctx.Connection.RemoteIpAddress;
            if (addr == null) { await next(ctx); return; }
            var ip = (addr.IsIPv4MappedToIPv6 ? addr.MapToIPv4() : addr).ToString();

            var cfg = await configs.GetAsync();
            var logCfg = await logConfigs.GetAsync();

            if (!cfg.Whitelist.Contains(ip))
            {
                if (await blocks.IsBlockedAsync(ip))
                {
                    stats.RecordBlocked(ip);
                    if (logCfg.ErrorMinStatus is > 0 and <= 403) LogRequest(ctx, logCfg, ip, path, StatusCodes.Status403Forbidden, 0, "IpBlocked");
                    await Reject(ctx, StatusCodes.Status403Forbidden, "IP của bạn đã bị chặn truy cập.");
                    return;
                }

                if (cfg.RatePerMin > 0 && await stats.IncrementRateAsync(ip) > cfg.RatePerMin)
                {
                    if (cfg.AutoBlockMinutes > 0)
                        await blocks.BlockAsync(ip, $"Vượt {cfg.RatePerMin} request/phút", "Auto", TimeSpan.FromMinutes(cfg.AutoBlockMinutes));

                    stats.RecordBlocked(ip);
                    if (logCfg.ErrorMinStatus is > 0 and <= 429) LogRequest(ctx, logCfg, ip, path, StatusCodes.Status429TooManyRequests, 0, "RateLimited");
                    ctx.Response.Headers["Retry-After"] = "60";
                    await Reject(ctx, StatusCodes.Status429TooManyRequests, "Bạn gửi quá nhiều request. Vui lòng thử lại sau.");
                    return;
                }
            }

            if (!cfg.Tracking)
            {
                await next(ctx);
                return;
            }

            var sw = Stopwatch.StartNew();
            try { await next(ctx); }
            finally
            {
                sw.Stop();
                // Request API của quản trị viên (trang admin tự gọi liên tục để làm mới) là thao tác quản lý, không phải lưu lượng người dùng:
                // không tính để số liệu không bị nhiễu. Lượt xem trang vẫn tính. (Vẫn bị giới hạn request như mọi IP.)
                var adminApi = TrafficStats.Classify(path) == true && ctx.User.IsInRole("Admin");
                var status = ctx.Response.StatusCode;
                if (!adminApi) stats.Record(ip, path, status, sw.ElapsedMilliseconds);
                // Request lỗi (>= 400) mà AuditFilter chưa ghi (GET, bị filter quyền chặn, lỗi trước MVC...) thì ghi tại đây
                if (logCfg.ErrorMinStatus > 0 && status >= logCfg.ErrorMinStatus && !ctx.Items.ContainsKey("audited"))
                    LogRequest(ctx, logCfg, ip, path, status, sw.ElapsedMilliseconds, null);
            }
        }

        private static void LogRequest(HttpContext ctx, LogConfig logCfg, string ip, string path, int status, long ms, string? error)
        {
            var user = ctx.User;
            AuditLogWriter.Write(new
            {
                at = DateTime.UtcNow.ToString("O"),
                user = user.Identity?.IsAuthenticated == true
                    ? (user.FindFirst(ClaimTypes.Name)?.Value ?? user.FindFirst(ClaimTypes.NameIdentifier)?.Value)
                    : null,
                roles = user.FindAll(ClaimTypes.Role).Select(c => c.Value).ToArray(),
                ip,
                method = ctx.Request.Method,
                path,
                action = (string?)null,
                status,
                ms,
                error
            }, logCfg.RetentionDays);
        }

        private static Task Reject(HttpContext ctx, int status, string message)
        {
            ctx.Response.StatusCode = status;
            ctx.Response.ContentType = "text/plain; charset=utf-8";
            return ctx.Response.WriteAsync(message);
        }
    }
}
