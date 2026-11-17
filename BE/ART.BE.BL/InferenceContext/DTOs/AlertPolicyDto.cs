namespace ART.BE.BL.InferenceContext.DTOs
{
    public class AlertPolicyDto
    {
        /// <summary>"Threshold" hoặc "TopN"</summary>
        public string Mode { get; set; } = "Threshold";
        public double Value { get; set; }
        public DateTime LastModifiedAt { get; set; }
        public string? LastModifiedBy { get; set; }
    }
}
