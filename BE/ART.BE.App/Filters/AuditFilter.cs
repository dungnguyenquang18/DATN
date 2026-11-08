using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using System.Diagnostics;
using System.Security.Claims;

namespace ART.BE.App.Filters
{
    /// <summary>
    /// Nhật ký thao tác: ghi mỗi request làm thay đổi dữ liệu (POST/PUT/PATCH/DELETE) thành một dòng JSON
    /// vào logs/audit-yyyyMMdd.log (JSON Lines). Không ghi nội dung request để tránh lộ mật khẩu/token.
    /// Biến AUDIT_LOG_DIR đổi thư mục lưu; bật/tắt và số ngày giữ file cấu hình ở tab Cấu hình của trang Nhật ký.
    /// </summary>
    public class AuditFilter(ART.BE.IL.SystemLogs.LogConfigProvider logConfig) : IAsyncActionFilter
    {
        private static readonly HashSet<string> Methods = new(StringComparer.OrdinalIgnoreCase) { "POST", "PUT", "PATCH", "DELETE" };

        // Quy ước đặt tên: action bắt đầu bằng Get/Search/Check hoặc kết thúc bằng Preview là action chỉ đọc
        private static readonly System.Text.RegularExpressions.Regex ReadOnlyAction =
            new(@"^(Get|Search|Check)|Preview$", System.Text.RegularExpressions.RegexOptions.Compiled);

        public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
        {
            var http = context.HttpContext;
            var cfg = await logConfig.GetAsync();
            if (!cfg.AuditEnabled || !Methods.Contains(http.Request.Method))
            {
                await next();
                return;
            }

            // POST chỉ để đọc dữ liệu (phân trang, kiểm tra trạng thái, xem trước...) không phải thao tác thay đổi: không ghi
            var name = (context.ActionDescriptor as ControllerActionDescriptor)?.ActionName ?? "";
            if (ReadOnlyAction.IsMatch(name))
            {
                await next();
                return;
            }

            var sw = Stopwatch.StartNew();
            var executed = await next();
            sw.Stop();

            try
            {
                var status = executed.Exception != null && !executed.ExceptionHandled
                    ? 500
                    : (executed.Result as IStatusCodeActionResult)?.StatusCode ?? http.Response.StatusCode;

                var descriptor = context.ActionDescriptor as ControllerActionDescriptor;
                var user = http.User;
                var entry = new
                {
                    at = DateTime.UtcNow.ToString("O"),
                    user = user.Identity?.IsAuthenticated == true
                        ? (user.FindFirst(ClaimTypes.Name)?.Value ?? user.FindFirst(ClaimTypes.NameIdentifier)?.Value)
                        : null,
                    roles = user.FindAll(ClaimTypes.Role).Select(c => c.Value).ToArray(),
                    ip = http.Connection.RemoteIpAddress?.ToString(),
                    method = http.Request.Method,
                    path = http.Request.Path.Value,
                    action = descriptor == null ? null : $"{descriptor.ControllerName}.{descriptor.ActionName}",
                    status,
                    ms = sw.ElapsedMilliseconds,
                    error = executed.Exception?.GetType().Name
                };
                http.Items["audited"] = true;
                ART.BE.IL.SystemLogs.AuditLogWriter.Write(entry, cfg.RetentionDays);
            }
            catch
            {
                // Ghi nhật ký không bao giờ được làm hỏng request
            }
        }
    }
}
