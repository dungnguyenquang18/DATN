using ART.BE.Shared.DTOs;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using System.Diagnostics;

namespace ART.BE.App.Filters
{
    public class ValidationFilter : IAsyncActionFilter
    {
        public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
        {
            if (!context.ModelState.IsValid)
            {
                var errors = context.ModelState
                    .Where(m => m.Value != null && m.Value.Errors.Count > 0)
                    .SelectMany(m => m.Value!.Errors.Select(e => e.ErrorMessage))
                    .Where(e => !string.IsNullOrWhiteSpace(e))
                    .ToList();

                var firstError = errors.FirstOrDefault() ?? "Dữ liệu không hợp lệ.";

                var errorResult = new ErrorResultDto
                {
                    DevMsg = "Dữ liệu đầu vào vi phạm các quy tắc validation.",
                    UserMsg = firstError,
                    MoreInfo = errors,
                    ErrorCode = "400",
                    TraceId = Activity.Current?.Id ?? context.HttpContext.TraceIdentifier
                };

                context.Result = new BadRequestObjectResult(errorResult);
                return;
            }

            await next();
        }
    }
}
