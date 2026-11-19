using System.ComponentModel;

namespace ART.BE.BL.JobContext.Enums
{
    public enum JobRunTrigger
    {
        [Description("Kích hoạt thủ công")]
        Manual = 0, 

        [Description("Kích hoạt theo lịch")]
        Schedule = 1, 

        [Description("Thử lại")]
        Retry = 2
    }
}
