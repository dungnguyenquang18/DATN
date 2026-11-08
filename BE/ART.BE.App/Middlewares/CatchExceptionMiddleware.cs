using ART.BE.Shared.Exceptions;
using ART.BE.Shared.DTOs;
using Microsoft.EntityFrameworkCore.Update.Internal;
using System.Text.Json;

namespace ART.BE.App.Middlewares
{
    public class CatchExceptionMiddleware : IMiddleware
    {
        private readonly ILogger<CatchExceptionMiddleware> _logger;

        public CatchExceptionMiddleware(ILogger<CatchExceptionMiddleware> logger)
        {
            _logger = logger;
        }

        public async Task InvokeAsync(HttpContext context, RequestDelegate next)
        {
            try
            {
                await next(context);
            }
            catch (BadRequestException ex)
            {
                await HandleException(context, ex, StatusCodes.Status400BadRequest);
            }
            catch (UnauthorizedException ex)
            {
                await HandleException(context, ex, StatusCodes.Status401Unauthorized);
            }
            catch (ForbiddenException ex)
            {
                await HandleException(context, ex, StatusCodes.Status403Forbidden);
            }
            catch (NotFoundException ex)
            {
                await HandleException(context, ex, StatusCodes.Status404NotFound);
            }
            catch (MvcViewException ex)
            {
                context.Response.Redirect(ex.RedirectTo ?? "/");
                return;
            }
            catch (Exception ex)
            {
                await HandleException(context, ex, StatusCodes.Status500InternalServerError);
            }
        }

        private async Task HandleException(HttpContext context, Exception ex, int statusCode)
        {
            string userMsg;
            string devMsg;

            if (ex is CustomException cusEx)
            {
                userMsg = cusEx.UserMsg;
                devMsg = cusEx.Message;
            }
            else
            {
                userMsg = "Đã xảy ra lỗi, vui lòng liên hệ admin để được hỗ trợ";
                devMsg = ex.Message;
            }

            // Đưa vị trí lỗi vào log
            var rootEx = GetInnermostException(ex);
            var shortSourceLine = GetShortSourceLine(rootEx.StackTrace ?? ex.StackTrace);
            var detailedDevMsg = string.IsNullOrEmpty(shortSourceLine)
                ? devMsg
                : $"[{shortSourceLine}] {devMsg}";

            context.Response.StatusCode = statusCode;
            context.Response.ContentType = "application/json";
            await context.Response.WriteAsync(JsonSerializer.Serialize(new ErrorResultDto
            {
                DevMsg = detailedDevMsg,
                UserMsg = userMsg,
                MoreInfo = ex.Data.Count > 0 ? ex.Data : null,
                TraceId = context.TraceIdentifier
            }, new JsonSerializerOptions()
            {
                PropertyNamingPolicy = JsonNamingPolicy.CamelCase
            }));

            if (statusCode ==  StatusCodes.Status500InternalServerError)
            {
                _logger.LogError(ex, "Exception caught in middleware: {DevMsg}", detailedDevMsg);
            }
        }

        private static Exception GetInnermostException(Exception ex)
        {
            while (ex.InnerException != null)
            {
                ex = ex.InnerException;
            }
            return ex;
        }

        private static string? GetShortSourceLine(string? stackTrace)
        {
            if (string.IsNullOrWhiteSpace(stackTrace)) return null;

            var lines = stackTrace.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (var line in lines)
            {
                if (line.Contains(" in ") && line.Contains(":line "))
                {
                    var parts = line.Split(" in ");
                    if (parts.Length > 1)
                    {
                        var fullPathWithLine = parts[1].Trim();
                        var lastSlashIndex = fullPathWithLine.LastIndexOfAny(new[] { '\\', '/' });
                        if (lastSlashIndex >= 0)
                        {
                            return fullPathWithLine.Substring(lastSlashIndex + 1);
                        }
                        return fullPathWithLine;
                    }
                }
            }

            return null;
        }
    }

    public static class CatchExceptionMiddlewareExtension
    {
        public static IServiceCollection AddCatchExceptionMiddleware(this IServiceCollection services)
        {
            services.AddTransient<CatchExceptionMiddleware>();
            return services;
        }
    }
}
