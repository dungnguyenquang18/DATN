using ART.BE.BL.Base;
using ART.BE.BL.Base.Impl;
using ART.BE.BL.JobContext.Entities;
using ART.BE.BL.JobContext.Enums;
using ART.BE.BL.JobContext.Services;
using ART.BE.Shared.Exceptions;
using Microsoft.Extensions.Logging;

namespace ART.BE.BL.JobContext.Services.Impl
{
    public class JobRunnerHostService : CRUDService<JobRunnerHost>, IJobRunnerHostService
    {
        public JobRunnerHostService(
            ILoggerFactory loggerFactory,
            IUnitOfWork unitOfWork) : base(loggerFactory, unitOfWork)
        {
        }

        // Chặn cập nhật khi host đang chạy
        protected override Task BeforeUpdateAsync<TUpdateRequest>(JobRunnerHost entity, TUpdateRequest request)
        {
            if (entity.Status == JobRunnerHostStatus.Running)
            {
                throw CustomException.BadRequest("Không thể cập nhật thông tin khi host đang chạy");
            }
            return Task.CompletedTask;
        }

        // Chặn xóa host
        protected override Task BeforeDeleteAsync(List<JobRunnerHost> deletedEntities)
        {
            throw CustomException.BadRequest("Không được phép xóa Host tác vụ");
        }

        // Bật hoặc tắt host tác vụ
        public async Task<JobRunnerHost> ToggleStatusAsync(Guid id)
        {
            var repo = _unitOfWork.Repository<JobRunnerHost>();
            var host = await repo.GetFirstAsync(h => h.GuidId == id);
            if (host == null)
            {
                throw CustomException.NotFound("Không tìm thấy Host tác vụ");
            }

            if (host.Status == JobRunnerHostStatus.Running)
            {
                // Runner đọc trạng thái này mỗi 5 giây: sẽ ngừng nhận job và hủy run đang chạy (tiến trình vẫn sống để bật lại)
                host.Status = JobRunnerHostStatus.Disabled;
                host.EndAt = DateTime.UtcNow;
            }
            else
            {
                // Bật chỉ có nghĩa khi tiến trình runner còn sống (còn gửi nhịp tim)
                var alive = host.Status != JobRunnerHostStatus.LostConnect
                            && host.LastPingAt != null
                            && host.LastPingAt > DateTime.UtcNow.AddSeconds(-20);
                if (!alive)
                {
                    throw CustomException.BadRequest("Tiến trình runner của host này không hoạt động. Hãy khởi động runner (JobRunner) trước.");
                }
                host.Status = JobRunnerHostStatus.Running;
                host.StartedAt = DateTime.UtcNow;
                host.EndAt = null;
            }

            repo.Update(host);
            await _unitOfWork.SaveChangesAsync();

            _logger.LogInformation("Host {HostName} chuyển trạng thái sang {Status}", host.Name, host.Status);
            return host;
        }
    }
}
