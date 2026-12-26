using ART.BE.BL.InferenceContext.Enums;

namespace ART.BE.BL.InferenceContext.Requests
{
    public class AlertPolicyUpdateRequest
    {
        public AlertMode Mode { get; set; }

        /// <summary>Ngưỡng xác suất trong (0, 1].</summary>
        public double Value { get; set; }

        /// <summary>Số thiết bị tối đa được cảnh báo mỗi chu kỳ, từ 1 trở lên. Bỏ trống = giữ nguyên.</summary>
        public int? TopN { get; set; }
    }
}
