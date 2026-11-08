using ART.BE.App.Utils;

namespace ART.BE.App.Middlewares
{
    public class CookieToBearerMiddleware : IMiddleware
    {
        public async Task InvokeAsync(HttpContext context, RequestDelegate next)
        {
            if (!context.Request.Headers.ContainsKey("Authorization"))
            {
                var token = CookieUtil.GetAccessToken(context.Request);
                if (!string.IsNullOrEmpty(token))
                {
                    context.Request.Headers["Authorization"] = $"Bearer {token}";
                }
            }

            await next(context);
        }
    }
}
