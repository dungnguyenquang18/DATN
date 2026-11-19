using ART.BE.Shared.Exceptions;
using Microsoft.AspNetCore.Http;
using System.Text.Json;

namespace ART.BE.Shared.Utils
{
    public static class ConvertUtil
    {
        public static async Task<byte[]> FromIFormFileToBytesAsync(IFormFile file)
        {
            try
            {
                await using var stream = new MemoryStream();
                await file.CopyToAsync(stream);
                var bytes = stream.ToArray();
                return bytes;
            }
            catch (Exception ex)
            {
                throw CustomException.ServerError(devMsg: "Chuyển đổi IFormFile -> bytes thất bại: " + ex.Message);
            }
        }

        public static byte[] FromBase64ToBytes(string base64)
        {
            try
            {
                // data:image/gif;base64,xxxxx
                var parts = base64.Split(',', 2);

                if (parts.Length != 2)
                    throw CustomException.ServerError(devMsg: "Cấu trúc base64 không hợp lệ");

                // image/gif
                var mimeType = parts[0]
                    .Replace("data:", "")
                    .Replace(";base64", "");
                var extension = mimeType switch
                {
                    "image/jpeg" => ".jpg",
                    "image/png" => ".png",
                    "image/gif" => ".gif",
                    "image/webp" => ".webp",
                    "image/svg+xml" => ".svg",
                    _ => throw CustomException.ServerError(devMsg: "Định dạng base64 không hợp lệ")
                };

                // xxxxx
                var base64Data = parts[1];
                return Convert.FromBase64String(base64Data);
            }
            catch (Exception ex)
            {
                throw CustomException.ServerError(devMsg: "Chuyển đổi base64 -> bytes thất bại: " + ex.Message);
            }
        }

        public static T ConvertTo<T>(this object value)
        {
            if (IsSimpleType(typeof(T)))
            {
                return (T)Convert.ChangeType(value, typeof(T));
            }

            var json = JsonSerializer.Serialize(value);
            return JsonSerializer.Deserialize<T>(json)!;
        }

        public static bool TryConvertTo<T>(this object value, out T? res)
        {
            try
            {
                if (IsSimpleType(typeof(T)) && value is not JsonElement)
                {
                    res = (T)Convert.ChangeType(value, typeof(T));
                    return true;
                }

                var json = JsonSerializer.Serialize(value);
                res = JsonSerializer.Deserialize<T>(json)!;
                return true; 
            }
            catch
            {
                res = default;
                return false;
            }
        }

        private static bool IsSimpleType(Type type)
        {
            type = Nullable.GetUnderlyingType(type) ?? type;

            return type.IsPrimitive
                || type.IsEnum
                || type == typeof(string)
                || type == typeof(decimal)
                || type == typeof(DateTime)
                || type == typeof(DateTimeOffset)
                || type == typeof(Guid);
        }
    }
}
