using System.Text.Json;
using System.Text.Json.Serialization;

namespace ART.BE.Shared.Utils
{
    public static class JsonUtil
    {
        private static readonly JsonSerializerOptions Options = new()
        {
            PropertyNameCaseInsensitive = true,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            WriteIndented = false,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
        };

        public static string ToJson<T>(T obj)
        {
            if (obj == null) return string.Empty;
            return JsonSerializer.Serialize(obj, Options);
        }

        public static T? FromJson<T>(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return default;
            try
            {
                return JsonSerializer.Deserialize<T>(json, Options);
            }
            catch
            {
                return default;
            }
        }
    }
}
