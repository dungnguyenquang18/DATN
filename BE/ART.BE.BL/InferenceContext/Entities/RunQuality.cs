using ART.BE.Shared.Base;

namespace ART.BE.BL.InferenceContext.Entities
{
    /// <summary>Chất lượng dữ liệu của cả chu kỳ (quan hệ 1-1 với InferenceRun). Psi null khi chưa có phân phối tham chiếu.</summary>
    public class RunQuality : BaseEntity
    {
        public long RunId { get; set; }
        public InferenceRun Run { get; set; } = null!;

        public long TotalLogs { get; set; }
        public double UnkRate { get; set; }
        public double? Psi { get; set; }
    }
}
