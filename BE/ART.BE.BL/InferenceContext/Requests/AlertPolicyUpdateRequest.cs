using ART.BE.BL.InferenceContext.Enums;

namespace ART.BE.BL.InferenceContext.Requests
{
    public class AlertPolicyUpdateRequest
    {
        public AlertMode Mode { get; set; }

        /// <summary>Threshold: xác suất trong (0, 1]. TopN: số nguyên từ 1 trở lên.</summary>
        public double Value { get; set; }
    }
}
