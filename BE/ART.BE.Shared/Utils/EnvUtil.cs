namespace ART.BE.Shared.Utils
{
    public class EnvUtil
    {
        public static string Get(string variableName)
        {
            var value = Environment.GetEnvironmentVariable(variableName);
            if (string.IsNullOrEmpty(value))
            {
                throw new InvalidOperationException($"Environment variable '{variableName}' is not set.");
            }
            return value;
        }

    }
    public class EnvNames
    {
        public const string BASE_POSTGRES_CONNECTION_STRING = nameof(BASE_POSTGRES_CONNECTION_STRING);
        public const string BASE_REDIS_CONNECTION_STRING = nameof(BASE_REDIS_CONNECTION_STRING);
        public const string BASE_ADMIN_EMAIL = nameof(BASE_ADMIN_EMAIL);
        public const string BASE_ADMIN_PASSWORD = nameof(BASE_ADMIN_PASSWORD);
        public const string BASE_SECRETKEY = nameof(BASE_SECRETKEY);
    }
}
