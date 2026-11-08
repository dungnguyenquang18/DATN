using ART.BE.BL.JobContext.Enums;
using System.Text.Json.Serialization;

namespace ART.BE.BL.JobContext.DTOs
{
    /// Một lần chạy của job (dùng cho màn lịch sử)
    public class JobRunDto
    {
        public Guid Id { get; set; }

        [JsonConverter(typeof(JsonStringEnumConverter))]
        public JobRunStatus Status { get; set; }

        [JsonConverter(typeof(JsonStringEnumConverter))]
        public JobRunTrigger Trigger { get; set; }

        public int AttemptNo { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? StartedAtUtc { get; set; }
        public DateTime? FinishedAtUtc { get; set; }
        public string? RunnerId { get; set; }
        public string? Error { get; set; }
        public bool HasLog { get; set; }

        public double? DurationSeconds =>
            StartedAtUtc.HasValue && FinishedAtUtc.HasValue
                ? Math.Max(0, (FinishedAtUtc.Value - StartedAtUtc.Value).TotalSeconds)
                : null;
    }

    /// Một đoạn log đọc nối tiếp từ vị trí offset
    public class JobRunLogDto
    {
        public bool Exists { get; set; }
        public string Content { get; set; } = "";
        public long NextOffset { get; set; }
        public long Size { get; set; }
        public bool Truncated { get; set; }     // true: chỉ trả phần cuối của log dài
        public bool IsActive { get; set; }      // run còn đang chạy => client nên đọc tiếp
    }
}
