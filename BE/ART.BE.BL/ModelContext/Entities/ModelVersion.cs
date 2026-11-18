using ART.BE.BL.InferenceContext.Entities;
using ART.BE.Shared.Base;

namespace ART.BE.BL.ModelContext.Entities
{
    /// <summary>Phiên bản mô hình dự báo, gắn với một phiên bản từ điển. Chỉ một bản IsActive tại một thời điểm.</summary>
    public class ModelVersion : BaseEntity
    {
        public string Name { get; set; } = string.Empty;
        public string ArtPath { get; set; } = string.Empty;
        public string? LgbmPath { get; set; }

        /// <summary>Trọng số kết hợp β giữa ART và LightGBM.</summary>
        public double CombineWeight { get; set; }

        public long DictionaryId { get; set; }
        public LogDictionary Dictionary { get; set; } = null!;

        public bool IsActive { get; set; }

        public ICollection<InferenceRun> Runs { get; set; } = new List<InferenceRun>();
    }
}
