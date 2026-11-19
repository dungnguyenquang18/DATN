using ART.BE.BL.InferenceContext.Enums;
using ART.BE.BL.ModelContext.Entities;
using ART.BE.Shared.Base;

namespace ART.BE.BL.InferenceContext.Entities
{
    /// <summary>Một chu kỳ suy luận (5 phút). WindowEndUtc (τ) là khoá duy nhất: chạy lại cùng cửa sổ không tạo bản ghi trùng.</summary>
    public class InferenceRun : BaseEntity
    {
        public DateTime WindowStartUtc { get; set; }
        public DateTime WindowEndUtc { get; set; }

        public DateTime? StartedAtUtc { get; set; }
        public DateTime? FinishedAtUtc { get; set; }
        public InferenceRunStatus Status { get; set; } = InferenceRunStatus.Running;
        public string? Error { get; set; }

        /// <summary>Phiên bản mô hình đã dùng (từ đó suy ra phiên bản từ điển).</summary>
        public long ModelVersionId { get; set; }
        public ModelVersion ModelVersion { get; set; } = null!;

        public ICollection<Prediction> Predictions { get; set; } = new List<Prediction>();
        public RunQuality? Quality { get; set; }
        public ICollection<DeviceQuality> DeviceQualities { get; set; } = new List<DeviceQuality>();
    }
}
