using System.ComponentModel;

namespace ART.BE.BL.JobContext.Enums
{
    public enum JobRunnerHostStatus
    {
        [Description("Đang chạy")]
        Running,

        [Description("Tắt")]
        Disabled,

        [Description("Đã bật")]
        Enabled,

        [Description("Mất kết nối")]
        LostConnect
    }
}
