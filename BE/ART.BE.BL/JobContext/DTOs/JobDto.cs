using ART.BE.BL.JobContext.Entities;
using ART.BE.BL.JobContext.Enums;
using Mapster;
using System.Text.Json.Serialization;

namespace ART.BE.BL.JobContext.DTOs
{
    public class JobDto
    {
        public Guid Id { get; set; }
        public string Name { get; set; }
        public string? Description { get; set; }
        public string JobType { get; set; }
        public string? PayloadJson { get; set; }
        public string? CronExpression { get; set; }
        public bool IsEnabled { get; set; }
        public DateTime? NextRunAtUtc { get; set; }
        public DateTime? LastRunAtUtc { get; set; }
        public bool AllowConcurrent { get; set; }
        public int? TimeoutSeconds { get; set; }
        public int MaxRetries { get; set; }
        public int RetryDelaySeconds { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime LastModifiedAt { get; set; }
    }

    public class JobDtoMapping : IRegister
    {
        public void Register(TypeAdapterConfig config)
        {
            config.NewConfig<Job, JobDto>()
                .Map(dto => dto.Id, e => e.GuidId);
        }
    }
}
