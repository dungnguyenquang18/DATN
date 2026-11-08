using ART.BE.BL.JobContext.Enums;
using ART.BE.BL.JobContext.Live;
using System.Text.Json.Serialization;

namespace ART.BE.BL.JobContext.DTOs
{
    public class JobStatusDto
    {
        public Dictionary<Guid, JobStatusDetailDto> Jobs { get; set; } = new();
    }

    public class JobStatusDetailDto
    {
        public Guid? RunId { get; set; }

        [JsonConverter(typeof(JsonStringEnumConverter))]
        public JobRunStatus? Status { get; set; }      // null = chưa từng chạy

        public DateTime? StartedAtUtc { get; set; }
        public DateTime? FinishedAtUtc { get; set; }
        public string? Error { get; set; }
        public string? RunnerId { get; set; }

        public RunLiveState? Live { get; set; }
    }
}