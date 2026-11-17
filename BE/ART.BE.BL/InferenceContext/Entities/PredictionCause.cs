using ART.BE.Shared.Base;

namespace ART.BE.BL.InferenceContext.Entities
{
    /// <summary>Mẫu log đóng góp vào dự báo, xếp hạng theo Ct. Nội dung mẫu tra qua LogTemplate của phiên bản từ điển.</summary>
    public class PredictionCause : BaseEntity
    {
        public long PredictionId { get; set; }
        public Prediction Prediction { get; set; } = null!;

        public short Rank { get; set; }
        public int ConceptId { get; set; }
        public double Ct { get; set; }
        public int Occurrences { get; set; }
    }
}
