using ART.BE.BL.DeviceContext.Entities;
using ART.BE.Shared.Base;

namespace ART.BE.BL.InferenceContext.Entities
{
    /// <summary>Kết quả dự báo của một thiết bị trong một chu kỳ.</summary>
    public class Prediction : BaseEntity
    {
        public long RunId { get; set; }
        public InferenceRun Run { get; set; } = null!;

        public long DeviceId { get; set; }
        public Device Device { get; set; } = null!;

        public double PArt { get; set; }
        public double? PLgbm { get; set; }
        public double PCombined { get; set; }

        /// <summary>Có được cảnh báo theo chính sách hiện hành hay không.</summary>
        public bool IsAlert { get; set; }

        public ICollection<PredictionCause> Causes { get; set; } = new List<PredictionCause>();
    }
}
