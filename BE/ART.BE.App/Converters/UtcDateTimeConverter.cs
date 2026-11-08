using System.Text.Json;
using System.Text.Json.Serialization;

namespace ART.BE.App.Converters
{
    /// <summary>
    /// Mọi DateTime trong hệ thống là UTC. Postgres/EF trả Kind=Unspecified nên mặc định
    /// JSON ra "2026-11-07T12:00:00" (không có Z) và trình duyệt hiểu nhầm là giờ local.
    /// Converter này luôn ghi ra dạng ISO có hậu tố Z; khi đọc, giá trị không có offset được coi là UTC.
    /// </summary>
    public sealed class UtcDateTimeConverter : JsonConverter<DateTime>
    {
        public override DateTime Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            var dt = reader.GetDateTime();
            return dt.Kind switch
            {
                DateTimeKind.Utc => dt,
                DateTimeKind.Local => dt.ToUniversalTime(),
                _ => DateTime.SpecifyKind(dt, DateTimeKind.Utc)
            };
        }

        public override void Write(Utf8JsonWriter writer, DateTime value, JsonSerializerOptions options)
        {
            var utc = value.Kind switch
            {
                DateTimeKind.Utc => value,
                DateTimeKind.Local => value.ToUniversalTime(),
                _ => DateTime.SpecifyKind(value, DateTimeKind.Utc)
            };
            writer.WriteStringValue(utc);   // ISO 8601 có 'Z'
        }
    }
}
