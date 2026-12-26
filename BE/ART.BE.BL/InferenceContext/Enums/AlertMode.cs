using System.Text.Json.Serialization;

namespace ART.BE.BL.InferenceContext.Enums
{
    /// <summary>Threshold: cảnh báo khi xác suất vượt ngưỡng. TopN: chế độ cũ, giữ lại để đọc bản ghi cũ (nay Top N áp dụng cùng với ngưỡng).</summary>
    [JsonConverter(typeof(JsonStringEnumConverter))]
    public enum AlertMode
    {
        Threshold = 0,
        TopN = 1
    }
}
