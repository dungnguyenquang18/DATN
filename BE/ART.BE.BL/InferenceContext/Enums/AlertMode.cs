using System.Text.Json.Serialization;

namespace ART.BE.BL.InferenceContext.Enums
{
    /// <summary>Threshold: cảnh báo khi xác suất vượt ngưỡng. TopN: không còn dùng, giữ lại để đọc bản ghi cũ.</summary>
    [JsonConverter(typeof(JsonStringEnumConverter))]
    public enum AlertMode
    {
        Threshold = 0,
        TopN = 1
    }
}
