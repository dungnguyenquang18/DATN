using System.Text.Json.Serialization;

namespace ART.BE.BL.JobContext.Worker
{
    [JsonConverter(typeof(JsonStringEnumConverter))]
    public enum WorkerParamType
    {
        String,
        Number,
        Bool,
        Select,

        /// <summary>Khoảng thời gian, lưu dạng chuỗi có đơn vị: "90m", "12h", "7d"</summary>
        Duration
    }

    public record WorkerParamOption(string Value, string Label);

    /// <summary>
    /// Khai báo một tham số của worker. Giao diện dựa vào đây để dựng form nhập (thay vì gõ JSON tay);
    /// giá trị cuối cùng vẫn được lưu trong Job.PayloadJson, key là Name.
    /// </summary>
    public record WorkerParam(
        string Name,
        string Label,
        WorkerParamType Type = WorkerParamType.String,
        bool Required = false,
        string? Default = null,
        string? Help = null,
        double? Min = null,
        double? Max = null,
        IReadOnlyList<WorkerParamOption>? Options = null);
}
