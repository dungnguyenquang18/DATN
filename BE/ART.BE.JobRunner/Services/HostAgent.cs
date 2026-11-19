using ART.BE.BL.JobContext.Entities;
using ART.BE.BL.JobContext.DTOs;
using ART.BE.BL.JobContext.Enums;
using ART.BE.BL.JobContext.Services;
using ART.BE.DL;
using ART.BE.IL.BackgroundJob;
using ART.BE.IL.BackgroundJob.Worker;
using Microsoft.EntityFrameworkCore;

namespace ART.BE.JobRunner.Services
{
    /// <summary>
    /// Đại diện tiến trình runner trong bảng JobRunnerHosts: tự đăng ký khi khởi động, gửi nhịp tim (LastPingAt)
    /// và đọc trạng thái mong muốn do Admin đặt (Running = nhận job, Disabled = tạm dừng).
    /// Tên host lấy từ biến môi trường RUNNER_NAME (mặc định là tên máy). Mỗi tiến trình runner cần một tên riêng.
    /// </summary>
    public class HostAgent(IServiceScopeFactory sf, IWorkerCatalog catalog, IHostMetricsStore metricsStore, ILogger<HostAgent> logger)
    {
        public string Name { get; } =
            Environment.GetEnvironmentVariable("RUNNER_NAME") is { Length: > 0 } n ? n.Trim() : Environment.MachineName;

        private readonly HostMetricsCollector _metrics = new();
        private long _id;
        private List<WorkerInfoDto> _workers = [];

        /// Tìm host theo tên (tạo mới nếu chưa có) rồi đánh dấu Running.
        public async Task RegisterAsync(CancellationToken ct)
        {
            using var scope = sf.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var now = DateTime.UtcNow;

            var host = await db.Set<JobRunnerHost>().FirstOrDefaultAsync(h => h.Name == Name, ct);
            if (host == null)
            {
                host = new JobRunnerHost
                {
                    GuidId = Guid.NewGuid(),
                    Name = Name,
                    CreatedAt = now,
                    CreatedBy = "runner"
                };
                db.Set<JobRunnerHost>().Add(host);
            }

            host.Status = JobRunnerHostStatus.Running;
            host.StartedAt = now;
            host.EndAt = null;
            host.LastPingAt = now;
            host.Message = null;
            host.LastModifiedAt = now;
            host.LastModifiedBy = "runner";
            await db.SaveChangesAsync(ct);

            _id = host.Id;
            logger.LogInformation("Runner đăng ký host '{Name}' (id {Id})", Name, _id);

            // Quét các worker đã đăng ký trong DI và khai báo lên Redis để App hiển thị danh sách chọn
            _workers = scope.ServiceProvider.GetServices<IWorker>().Select(w => new WorkerInfoDto
            {
                Name = w.Name,
                DisplayName = w.DisplayName,
                Description = w.Description,
                Parameters = w.Parameters.ToList()
            }).ToList();
            logger.LogInformation("Runner có {Count} worker: {Names}", _workers.Count, string.Join(", ", _workers.Select(w => w.Name)));
            await PublishWorkersAsync();
        }

        // Làm mới danh mục worker (hạn 30 giây) theo nhịp tim. Lỗi Redis không ảnh hưởng việc chạy job.
        private async Task PublishWorkersAsync()
        {
            try { await catalog.PublishAsync(Name, _workers); }
            catch (Exception ex) { logger.LogDebug(ex, "Không khai báo được danh mục worker lên Redis"); }
        }

        // Đo và đẩy thông số máy lên Redis (hạn 30 giây). Lỗi đo hoặc Redis không ảnh hưởng việc chạy job.
        private async Task PublishMetricsAsync()
        {
            try { await metricsStore.PublishAsync(Name, _metrics.Collect()); }
            catch (Exception ex) { logger.LogDebug(ex, "Không đẩy được thông số máy lên Redis"); }
        }

        /// Ghi nhịp tim, trả về trạng thái hiện tại trong DB (null nếu dòng host đã bị xóa).
        public async Task<JobRunnerHostStatus?> HeartbeatAsync(CancellationToken ct)
        {
            using var scope = sf.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var now = DateTime.UtcNow;

            // Watchdog có thể đã đánh dấu LostConnect (mất nhịp tim tạm thời): có nhịp tim lại thì về Running
            await db.Set<JobRunnerHost>()
                .Where(h => h.Id == _id && h.Status == JobRunnerHostStatus.LostConnect)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(h => h.Status, JobRunnerHostStatus.Running)
                    .SetProperty(h => h.Message, (string?)null)
                    .SetProperty(h => h.EndAt, (DateTime?)null), ct);

            var updated = await db.Set<JobRunnerHost>()
                .Where(h => h.Id == _id)
                .ExecuteUpdateAsync(s => s.SetProperty(h => h.LastPingAt, now), ct);
            if (updated == 0) return null;

            await PublishMetricsAsync();

            var status = await db.Set<JobRunnerHost>().AsNoTracking()
                .Where(h => h.Id == _id)
                .Select(h => (JobRunnerHostStatus?)h.Status)
                .FirstOrDefaultAsync(ct);

            // Host đang bị tắt thì không nhận job nên không khai báo worker (để giao diện báo đúng là chưa có runner)
            if (status != JobRunnerHostStatus.Disabled) await PublishWorkersAsync();
            return status;
        }

        /// Tiến trình sắp thoát: ghi Disabled để giao diện không báo nhầm là đang chạy.
        public async Task MarkStoppedAsync()
        {
            try
            {
                using var scope = sf.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var now = DateTime.UtcNow;
                await db.Set<JobRunnerHost>()
                    .Where(h => h.Id == _id)
                    .ExecuteUpdateAsync(s => s
                        .SetProperty(h => h.Status, JobRunnerHostStatus.Disabled)
                        .SetProperty(h => h.EndAt, now)
                        .SetProperty(h => h.Message, "Tiến trình runner đã dừng")
                        .SetProperty(h => h.LastModifiedAt, now));
            }
            catch (Exception ex) { logger.LogWarning(ex, "Không ghi được trạng thái dừng của host"); }
        }
    }
}
