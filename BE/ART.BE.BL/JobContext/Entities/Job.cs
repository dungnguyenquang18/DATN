using ART.BE.BL.JobContext.Enums;
using ART.BE.Shared.Base;

namespace ART.BE.BL.JobContext.Entities
{
    public class Job : BaseEntity
    {
        public string Name { get; set; }
        public string? Description { get; set; }

        public string JobType { get; set; } = "";
        public string? PayloadJson { get; set; }

        public string? CronExpression { get; set; }
        public bool IsEnabled { get; set; } = true;
        public DateTime? NextRunAtUtc { get; set; }
        public DateTime? LastRunAtUtc { get; set; }

        public bool AllowConcurrent { get; set; }
        public int? TimeoutSeconds { get; set; }

        public int MaxRetries { get; set; }          // 0 = không retry
        public int RetryDelaySeconds { get; set; } = 30;

        public List<JobRun> Runs { get; set; } = new();
    }
}
