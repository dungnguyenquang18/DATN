using ART.BE.BL.JobContext.Enums;
using ART.BE.Shared.Base;

namespace ART.BE.BL.JobContext.Entities
{
    public class JobRun : BaseEntity
    {
        public long JobId { get; set; }
        public Job Job { get; set; }

        public JobRunStatus Status { get; set; } = JobRunStatus.Queued;
        public JobRunTrigger Trigger { get; set; }

        /// Snapshot tại lúc start: sửa Job khi đang chạy không ảnh hưởng run này
        public string JobTypeSnapshot { get; set; } = "";
        public string? PayloadSnapshotJson { get; set; }
        public int? TimeoutSecondsSnapshot { get; set; }

        public DateTime? StartedAtUtc { get; set; }
        public DateTime? FinishedAtUtc { get; set; }

        public string? RunnerId { get; set; }
        public string? LogPath { get; set; }
        public string? Error { get; set; }
        public string? ResultJson { get; set; }

        // Retry
        public long? RetryOfRunId { get; set; }
        public int AttemptNo { get; set; } = 1;

        /// = JobId khi run đang active và job KHÔNG cho chạy chồng, ngược lại null.
        /// Unique index trên cột này => DB chặn 2 run active cùng lúc (không bị race).
        /// BẮT BUỘC set về null khi run sang trạng thái cuối.
        public Guid? ActiveLockKey { get; set; }
    }
}
