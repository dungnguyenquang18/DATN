namespace ART.BE.BL.InferenceContext.DTOs
{
    public class AlertPolicyDto
    {
        /// <summary>Luôn là "Threshold"</summary>
        public string Mode { get; set; } = "Threshold";
        public double Value { get; set; }
        /// <summary>Số thiết bị tối đa được cảnh báo mỗi chu kỳ, lấy từ xác suất cao xuống trong các thiết bị đạt ngưỡng</summary>
        public int TopN { get; set; }
        public DateTime LastModifiedAt { get; set; }
        public string? LastModifiedBy { get; set; }
    }
}
