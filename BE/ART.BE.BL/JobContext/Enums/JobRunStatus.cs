using System.ComponentModel;

namespace ART.BE.BL.JobContext.Enums
{
    public enum JobRunStatus
    {
        [Description("Đã đẩy vào hàng đợi")]
        Queued = 0,

        [Description("Đang chạy")]
        Running = 1,

        [Description("Hoàn thành")]
        Succeeded = 2,

        [Description("Thất bại")]
        Failed = 3,

        [Description("Đang hủy")]
        Cancelling = 4,

        [Description("Đã hủy")]
        Cancelled = 5,

        [Description("Hết thời gian chạy")]
        TimedOut = 6
    }

    public static class JobRunStatusExtensions
    {
        public static bool IsActive(this JobRunStatus s) =>
            s is JobRunStatus.Queued or JobRunStatus.Running or JobRunStatus.Cancelling;
    }
}
