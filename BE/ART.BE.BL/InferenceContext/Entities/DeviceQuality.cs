using ART.BE.BL.DeviceContext.Entities;
using ART.BE.BL.InferenceContext.Enums;
using ART.BE.Shared.Base;

namespace ART.BE.BL.InferenceContext.Entities
{
    /// <summary>Chất lượng dữ liệu của một thiết bị trong một chu kỳ.</summary>
    public class DeviceQuality : BaseEntity
    {
        public long RunId { get; set; }
        public InferenceRun Run { get; set; } = null!;

        public long DeviceId { get; set; }
        public Device Device { get; set; } = null!;

        public int LogCount { get; set; }
        public double UnkRate { get; set; }
        public DeviceQualityStatus Status { get; set; } = DeviceQualityStatus.Ok;
    }
}
