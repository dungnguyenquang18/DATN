namespace ART.BE.BL.JobContext.Live
{
    public interface IRunReporter
    {
        Task ReportAsync(string? message, IDictionary<string, double>? metrics = null);

        /// Ghi một dòng vào log của lần chạy này (xem được ở màn lịch sử chạy)
        void Log(string message);

        /// Ghi một dòng lỗi vào log của lần chạy này
        void LogError(string message);
    }
}
