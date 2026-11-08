using ART.BE.BL.IdentityContext.DTOs;

namespace ART.BE.App.Utils
{
    public static class CookieUtil
    {
        public const string ACCESS_TOKEN_COOKIE = "access_token";
        public const string REFRESH_TOKEN_COOKIE = "refresh_token";

        public static string? GetAccessToken(HttpRequest request)
        {
            var authHeader = request.Headers["Authorization"].FirstOrDefault();
            if (!string.IsNullOrEmpty(authHeader) && authHeader.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
            {
                return authHeader["Bearer ".Length..].Trim();
            }

            if (request.Cookies.TryGetValue(ACCESS_TOKEN_COOKIE, out var cookieAccessToken) && !string.IsNullOrEmpty(cookieAccessToken))
            {
                return cookieAccessToken;
            }

            return null;
        }

        public static string? GetRefreshToken(HttpRequest request)
        {
            if (request.Cookies.TryGetValue(REFRESH_TOKEN_COOKIE, out var refreshToken) && !string.IsNullOrEmpty(refreshToken))
            {
                return refreshToken;
            }

            return null;
        }

        public static void SetAuthCookies(HttpResponse response, UserTokenDto token)
        {
            var isHttps = response.HttpContext.Request.IsHttps;

            if (!string.IsNullOrEmpty(token.AccessToken))
            {
                response.Cookies.Append(ACCESS_TOKEN_COOKIE, token.AccessToken, new CookieOptions
                {
                    HttpOnly = true,
                    Secure = isHttps,
                    SameSite = SameSiteMode.Lax,
                    Expires = token.ExpiresAt
                });
            }

            if (!string.IsNullOrEmpty(token.RefreshToken))
            {
                response.Cookies.Append(REFRESH_TOKEN_COOKIE, token.RefreshToken, new CookieOptions
                {
                    HttpOnly = true,
                    Secure = isHttps,
                    SameSite = SameSiteMode.Lax,
                    Expires = DateTime.UtcNow.AddDays(7)
                });
            }
        }

        public static void ClearAuthCookies(HttpResponse response)
        {
            response.Cookies.Delete(ACCESS_TOKEN_COOKIE);
            response.Cookies.Delete(REFRESH_TOKEN_COOKIE);
        }
    }
}
