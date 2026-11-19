using System.Text.Json.Serialization;

namespace ART.BE.BL.InferenceContext.Enums
{
    /// <summary>Threshold: cảnh báo khi xác suất vượt ngưỡng. TopN: cảnh báo N thiết bị có xác suất cao nhất.</summary>
    [JsonConverter(typeof(JsonStringEnumConverter))]
    public enum AlertMode
    {
        Threshold = 0,
        TopN = 1
    }
}
