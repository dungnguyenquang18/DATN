using ART.BE.BL.InferenceContext.Enums;
using ART.BE.Shared.Base;

namespace ART.BE.BL.InferenceContext.Entities
{
    /// <summary>Chính sách cảnh báo. Người và thời điểm cập nhật lấy từ LastModifiedBy / LastModifiedAt.</summary>
    public class AlertPolicy : BaseEntity
    {
        public AlertMode Mode { get; set; } = AlertMode.Threshold;

        /// <summary>Ngưỡng xác suất (Threshold) hoặc giá trị N (TopN).</summary>
        public double Value { get; set; }
    }
}
