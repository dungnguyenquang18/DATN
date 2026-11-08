using ART.BE.BL.Base;
using ART.BE.BL.JobContext.DTOs;
using ART.BE.BL.JobContext.Entities;
using ART.BE.BL.JobContext.Enums;
using ART.BE.BL.JobContext.Requests;
using ART.BE.Shared.DTOs;

namespace ART.BE.BL.JobContext.Services
{
    public interface IJobService : ICRUDService<Job>
    {
        Task<int> StartJobsAsync(JobStartRequest request);
        Task<int> KillJobsAsync(JobKillRequest request);
        Task<JobStatusDto> CheckStatusAsync(JobCheckStatusRequest request);

        /// Tạo 1 run mới (Queued) rồi đẩy vào hàng đợi. Trả về null nếu job không tồn tại hoặc đang chạy (không cho chạy chồng).
        Task<long?> StartRunAsync(long jobId, JobRunTrigger trigger);

        /// Lịch sử các lần chạy của một job (mới nhất trước)
        Task<Paginated<JobRunDto>> GetRunsAsync(Guid jobId, JobRunPagingRequest request);

        /// Đọc log của một lần chạy từ vị trí offset (offset &lt; 0: đọc phần cuối)
        Task<JobRunLogDto> ReadRunLogAsync(Guid runId, long offset);

        /// Danh sách worker để chọn khi tạo job: worker do runner đang sống khai báo + các loại đã dùng trong job nhưng đang không có runner
        Task<List<WorkerInfoDto>> GetWorkersAsync();
    }
}
