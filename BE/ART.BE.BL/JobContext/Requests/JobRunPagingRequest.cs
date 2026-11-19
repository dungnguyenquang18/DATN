using ART.BE.Shared.Requests;

namespace ART.BE.BL.JobContext.Requests
{
    public class JobRunPagingRequest : PagingRequest
    {
        /// Lọc theo trạng thái (tên enum, ví dụ Failed); bỏ trống = tất cả
        public string? Status { get; set; }
    }

    public class CronPreviewRequest
    {
        public string? Cron { get; set; }
        public int Count { get; set; } = 5;
    }
}
