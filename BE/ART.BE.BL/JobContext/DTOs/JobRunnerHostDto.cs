using ART.BE.BL.JobContext.Entities;
using ART.BE.BL.JobContext.Enums;
using Mapster;
using System.Text.Json.Serialization;

namespace ART.BE.BL.JobContext.DTOs
{
    public class JobRunnerHostDto
    {
        public Guid Id { get; set; }
        public string Name { get; set; }
        [JsonConverter(typeof(JsonStringEnumConverter))]
        public JobRunnerHostStatus Status { get; set; }
        public DateTime? LastPingAt { get; set; }
        public DateTime? StartedAt { get; set; }
        public DateTime? EndAt { get; set; }
        public string? Message { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime LastModifiedAt { get; set; }
    }

    public class JobRunnerHostDtoMapping : IRegister
    {
        public void Register(TypeAdapterConfig config)
        {
            config.NewConfig<JobRunnerHost, JobRunnerHostDto>()
                .Map(dto => dto.Id, e => e.GuidId);
        }
    }
}
