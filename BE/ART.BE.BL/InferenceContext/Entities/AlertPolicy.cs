using ART.BE.BL.InferenceContext.Enums;
using ART.BE.Shared.Base;

namespace ART.BE.BL.InferenceContext.Entities
{
    /// <summary>Chính sách cảnh báo. Người và thời điểm cập nhật lấy từ LastModifiedBy / LastModifiedAt.</summary>
    public class AlertPolicy : BaseEntity
    {
        public AlertMode Mode { get; set; } = AlertMode.Threshold;

        /// <summary>Ngưỡng xác suất trong (0, 1].</summary>
        public double Value { get; set; }
    }
}
