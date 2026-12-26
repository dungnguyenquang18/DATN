using ART.BE.Shared.Base;

namespace ART.BE.BL.ModelContext.Entities
{
    /// <summary>Một lần đổi mô hình đang phục vụ. Người đổi và thời điểm nằm ở CreatedBy, CreatedAt.</summary>
    public class ModelActivation : BaseEntity
    {
        public long ModelVersionId { get; set; }
        public ModelVersion ModelVersion { get; set; } = null!;

        /// <summary>Bản đang chạy trước đó; null = lần kích hoạt đầu tiên</summary>
        public long? PreviousModelVersionId { get; set; }
        public ModelVersion? PreviousModelVersion { get; set; }

        public bool IsRollback { get; set; }
    }
}
