using ART.BE.BL.JobContext.Enums;
using ART.BE.Shared.Base;

namespace ART.BE.BL.JobContext.Entities
{
    public class JobRunnerHost : BaseEntity
    {
        public string Name { get; set; }
        public JobRunnerHostStatus Status { get; set; }
        public DateTime? LastPingAt { get; set; }
        public DateTime? StartedAt { get; set; }
        public DateTime? EndAt { get; set; }
        public string? Message { get; set; }
    }
}
