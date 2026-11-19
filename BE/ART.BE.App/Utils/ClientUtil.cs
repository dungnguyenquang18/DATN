using Microsoft.AspNetCore.Http;

namespace ART.BE.App.Utils
{
    public static class ClientUtil
    {
        public const string CLIENT_TYPE_HEADER = "X-Client-Type";

        public static bool IsMobileClient(HttpRequest request)
        {
            if (request.Headers.TryGetValue(CLIENT_TYPE_HEADER, out var clientType))
            {
                if (clientType.ToString().Equals("mobile", StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            var userAgent = request.Headers["User-Agent"].ToString();
            if (string.IsNullOrEmpty(userAgent)) return false;

            return userAgent.Contains("Dart", StringComparison.OrdinalIgnoreCase) ||
                   userAgent.Contains("okhttp", StringComparison.OrdinalIgnoreCase) ||
                   userAgent.Contains("CFNetwork", StringComparison.OrdinalIgnoreCase);
        }
    }
}
