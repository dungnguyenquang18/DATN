using ART.BE.BL.InferenceContext.Enums;

namespace ART.BE.BL.InferenceContext.Requests
{
    public class AlertPolicyUpdateRequest
    {
        public AlertMode Mode { get; set; }

        /// <summary>Ngưỡng xác suất trong (0, 1].</summary>
        public double Value { get; set; }

        /// <summary>Số mẫu log nguyên nhân tối đa cho mỗi thiết bị cảnh báo. Bỏ trống = giữ nguyên.</summary>
        public int? CauseTopN { get; set; }
    }
}
