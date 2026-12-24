namespace ART.BE.BL.InferenceContext.DTOs
{
    public class AlertPolicyDto
    {
        /// <summary>Luôn là "Threshold"</summary>
        public string Mode { get; set; } = "Threshold";
        public double Value { get; set; }
        /// <summary>Số mẫu log nguyên nhân tối đa cho mỗi thiết bị cảnh báo</summary>
        public int CauseTopN { get; set; }
        public DateTime LastModifiedAt { get; set; }
        public string? LastModifiedBy { get; set; }
    }
}
