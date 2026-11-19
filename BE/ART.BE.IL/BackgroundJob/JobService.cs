using ART.BE.BL.Base;
using ART.BE.BL.Base.Impl;
using ART.BE.BL.JobContext.DTOs;
using ART.BE.BL.JobContext.Entities;
using ART.BE.BL.JobContext.Enums;
using ART.BE.BL.JobContext.Live;
using ART.BE.BL.JobContext.Requests;
using ART.BE.BL.JobContext.Services;
using ART.BE.DL;
using ART.BE.Shared.DTOs;
using ART.BE.Shared.Exceptions;
using Cronos;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace ART.BE.IL.BackgroundJob
{
    public class JobService
    (
        AppDbContext db,
        IJobPublisher publisher,
        IRunLiveService live,
        IWorkerCatalog workerCatalog,
        ILoggerFactory loggerFactory,
        IUnitOfWork unitOfWork
    ) : CRUDService<Job>(loggerFactory, unitOfWork), IJobService
    {
        private readonly ILogger _log = loggerFactory.CreateLogger<JobService>();

        #region Lịch chạy (cron)

        protected override Task BeforeCreateAsync<TCreateRequest>(Job entity, TCreateRequest request)
        {
            ApplySchedule(entity);
            return Task.CompletedTask;
        }

        protected override Task BeforeUpdateAsync<TUpdateRequest>(Job entity, TUpdateRequest request)
        {
            ApplySchedule(entity);
            return Task.CompletedTask;
        }

        /// Kiểm tra cron và tính NextRunAtUtc. Không có cron hoặc job tắt => không có lần chạy kế tiếp.
        private static void ApplySchedule(Job job)
        {
            var cron = job.CronExpression?.Trim();
            job.CronExpression = string.IsNullOrEmpty(cron) ? null : cron;

            if (job.CronExpression is null)
            {
                job.NextRunAtUtc = null;
                return;
            }

            try
            {
                var next = CronHelper.GetNextUtc(job.CronExpression, DateTime.UtcNow);
                job.NextRunAtUtc = job.IsEnabled ? next : null;
            }
            catch (CronFormatException ex)
            {
                throw CustomException.BadRequest(
                    "Biểu thức Cron không hợp lệ (cần 5 trường, ví dụ: */5 * * * *)",
                    $"Cron '{job.CronExpression}': {ex.Message}");
            }
        }

        #endregion

        public async Task<JobStatusDto> CheckStatusAsync(JobCheckStatusRequest request)
        {
            var rows = await db.Set<Job>().AsNoTracking()
                .Where(j => request.JobIds.Contains(j.GuidId))
                .Select(j => new
                {
                    j.GuidId,
                    j.NextRunAtUtc,
                    j.LastRunAtUtc,
                    Run = j.Runs.OrderByDescending(r => r.Id)
                        .Select(r => new { r.GuidId, r.Status, r.StartedAtUtc, r.FinishedAtUtc, r.Error, r.RunnerId })
                        .FirstOrDefault()
                })
                .ToListAsync();

            // Lấy dữ liệu sống của các run đang active (Redis lỗi thì bỏ qua, không làm hỏng API)
            var lives = new Dictionary<Guid, RunLiveState>();
            var activeRunIds = rows
                .Where(x => x.Run is { } r && r.Status.IsActive())
                .Select(x => x.Run!.GuidId).ToList();
            if (activeRunIds.Count > 0)
            {
                try { lives = await live.GetManyAsync(activeRunIds); }
                catch (Exception ex) { _log.LogWarning(ex, "Đọc dữ liệu live từ Redis lỗi (bỏ qua)"); }
            }

            return new JobStatusDto
            {
                Jobs = rows.ToDictionary(x => x.GuidId, x => new JobStatusDetailDto
                {
                    RunId = x.Run?.GuidId,
                    NextRunAtUtc = x.NextRunAtUtc,
                    LastRunAtUtc = x.LastRunAtUtc,
                    Status = x.Run?.Status,
                    StartedAtUtc = x.Run?.StartedAtUtc,
                    FinishedAtUtc = x.Run?.FinishedAtUtc,
                    Error = x.Run?.Error,
                    RunnerId = x.Run?.RunnerId,
                    Live = x.Run is not null && lives.TryGetValue(x.Run.GuidId, out var l) ? l : null
                })
            };
        }

        public async Task<Paginated<JobRunDto>> GetRunsAsync(Guid jobId, JobRunPagingRequest request)
        {
            var id = await db.Set<Job>().AsNoTracking()
                .Where(j => j.GuidId == jobId)
                .Select(j => (long?)j.Id)
                .FirstOrDefaultAsync();
            if (id is null) throw CustomException.NotFound("Không tìm thấy tác vụ");

            var query = db.Set<JobRun>().AsNoTracking().Where(r => r.JobId == id);
            if (!string.IsNullOrWhiteSpace(request.Status) &&
                Enum.TryParse<JobRunStatus>(request.Status, true, out var status))
                query = query.Where(r => r.Status == status);

            var pageSize = Math.Clamp(request.PageSize, 1, 200);
            var pageIndex = Math.Max(1, request.PageIndex);

            var total = await query.CountAsync();
            var items = await query
                .OrderByDescending(r => r.Id)
                .Skip((pageIndex - 1) * pageSize)
                .Take(pageSize)
                .Select(r => new JobRunDto
                {
                    Id = r.GuidId,
                    Status = r.Status,
                    Trigger = r.Trigger,
                    AttemptNo = r.AttemptNo,
                    CreatedAt = r.CreatedAt,
                    StartedAtUtc = r.StartedAtUtc,
                    FinishedAtUtc = r.FinishedAtUtc,
                    RunnerId = r.RunnerId,
                    Error = r.Error,
                    HasLog = r.LogPath != null
                })
                .ToListAsync();

            return new Paginated<JobRunDto> { TotalItems = total, PageIndex = pageIndex, PageSize = pageSize, Items = items };
        }

        public async Task<JobRunLogDto> ReadRunLogAsync(Guid runId, long offset)
        {
            var run = await db.Set<JobRun>().AsNoTracking()
                .Where(r => r.GuidId == runId)
                .Select(r => new { r.LogPath, r.Status })
                .FirstOrDefaultAsync();
            if (run is null) throw CustomException.NotFound("Không tìm thấy lần chạy");

            // Đọc trạng thái TRƯỚC khi đọc file: nếu đã kết thúc thì file chắc chắn đã đầy đủ
            var active = run.Status.IsActive();
            if (string.IsNullOrEmpty(run.LogPath))
                return new JobRunLogDto { Exists = false, IsActive = active };

            // Run đã xong và có S3: đọc bản đã upload; chưa có/lỗi thì dùng file cục bộ (cùng máy với runner)
            JobLogStore.ReadResult res;
            if (!active && S3LogStorage.Enabled)
            {
                try { res = await S3LogStorage.ReadAsync(run.LogPath, offset); }
                catch (Exception ex)
                {
                    _log.LogWarning(ex, "Đọc log từ S3 lỗi (run {RunId}), dùng file cục bộ", runId);
                    res = new JobLogStore.ReadResult(false, "", 0, 0, false);
                }
                if (!res.Exists) res = await JobLogStore.ReadAsync(run.LogPath, offset);
            }
            else
            {
                res = await JobLogStore.ReadAsync(run.LogPath, offset);
            }

            return new JobRunLogDto
            {
                Exists = res.Exists,
                Content = res.Content,
                NextOffset = res.NextOffset,
                Size = res.Size,
                Truncated = res.Truncated,
                IsActive = active
            };
        }

        public async Task<List<WorkerInfoDto>> GetWorkersAsync()
        {
            List<WorkerInfoDto> workers;
            try { workers = await workerCatalog.GetAsync(); }
            catch (Exception ex)
            {
                _log.LogWarning(ex, "Không đọc được danh mục worker từ Redis");
                workers = [];
            }

            // Loại worker đã dùng trong job nhưng hiện không có runner nào khai báo: vẫn hiện để sửa/xem job cũ
            var known = workers.Select(w => w.Name).ToHashSet();
            var used = await db.Set<Job>().AsNoTracking()
                .Select(j => j.JobType).Distinct().ToListAsync();
            foreach (var type in used.Where(t => !string.IsNullOrWhiteSpace(t) && !known.Contains(t)))
            {
                workers.Add(new WorkerInfoDto { Name = type, DisplayName = type, Online = false });
            }

            return workers.OrderBy(w => w.DisplayName).ThenBy(w => w.Name).ToList();
        }

        public async Task<int> KillJobsAsync(JobKillRequest request)
        {
            var runIds = await db.Set<JobRun>().AsNoTracking()
                .Where(r => request.JobIds.Contains(r.Job.GuidId) &&
                            (r.Status == JobRunStatus.Queued || r.Status == JobRunStatus.Running))
                .Select(r => r.Id).ToListAsync();

            var success = 0;
            foreach (var id in runIds)
                if (await CancelRunAsync(id)) success++;
            return success;
        }

        public async Task<int> StartJobsAsync(JobStartRequest request)
        {
            var ids = await db.Set<Job>().AsNoTracking()
                .Where(j => request.JobIds.Contains(j.GuidId))
                .Select(j => j.Id).ToListAsync();

            var success = 0;
            foreach (var id in ids)
                if (await StartRunAsync(id, JobRunTrigger.Manual) is not null) success++;
            return success;
        }

        #region Private
        public async Task<long?> StartRunAsync(long jobId, JobRunTrigger trigger)
        {
            var job = await db.Set<Job>().AsNoTracking()
                .FirstOrDefaultAsync(j => j.Id == jobId);
            if (job is null) return null;

            var run = new JobRun
            {
                GuidId = Guid.NewGuid(),
                JobId = job.Id,
                Status = JobRunStatus.Queued,
                Trigger = trigger,
                JobTypeSnapshot = job.JobType,
                PayloadSnapshotJson = job.PayloadJson,
                TimeoutSecondsSnapshot = job.TimeoutSeconds,
                ActiveLockKey = job.AllowConcurrent ? null : job.GuidId
            };
            db.Set<JobRun>().Add(run);

            try { await db.SaveChangesAsync(); }
            catch (DbUpdateException ex) when (!job.AllowConcurrent)
            {
                _log.LogInformation(ex, "Job {JobId} đang chạy, bỏ qua start", jobId);   // vi phạm unique ActiveLockKey
                db.Entry(run).State = EntityState.Detached;
                return null;
            }

            // Phát "Queued" TRƯỚC khi đẩy message: runner nhanh có thể phát "Running" ngay sau đó
            await PublishStatusAsync(run.GuidId, job.GuidId, JobRunStatus.Queued);

            try { await publisher.PublishStartAsync(run.Id); }
            catch (Exception ex)
            {
                // Run vẫn Queued trong DB, Watchdog (P7) sẽ publish lại
                _log.LogError(ex, "Publish start lỗi, run {RunId}", run.Id);
            }
            return run.Id;
        }

        public async Task<bool> CancelRunAsync(long runId)
        {
            var info = await db.Set<JobRun>().AsNoTracking()
                .Where(r => r.Id == runId)
                .Select(r => new { r.GuidId, JobGuid = r.Job.GuidId })
                .FirstOrDefaultAsync();
            if (info is null) return false;

            // Đang chờ: hủy thẳng. Runner nhận message sau sẽ claim thất bại và bỏ qua.
            var q = await db.Set<JobRun>()
                .Where(r => r.Id == runId && r.Status == JobRunStatus.Queued)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(r => r.Status, JobRunStatus.Cancelled)
                    .SetProperty(r => r.FinishedAtUtc, DateTime.UtcNow)
                    .SetProperty(r => r.ActiveLockKey, (Guid?)null));
            if (q > 0)
            {
                await PublishStatusAsync(info.GuidId, info.JobGuid, JobRunStatus.Cancelled);
                return true;
            }

            // Đang chạy: đánh dấu Cancelling rồi broadcast cho các runner
            var n = await db.Set<JobRun>()
                .Where(r => r.Id == runId && r.Status == JobRunStatus.Running)
                .ExecuteUpdateAsync(s => s.SetProperty(r => r.Status, JobRunStatus.Cancelling));
            if (n == 0) return false;

            // Phát "Cancelling" TRƯỚC lệnh cancel: runner có thể phát "Cancelled" ngay sau đó
            await PublishStatusAsync(info.GuidId, info.JobGuid, JobRunStatus.Cancelling);
            await publisher.PublishCancelAsync(runId);
            return true;
        }

        private async Task PublishStatusAsync(Guid runId, Guid jobId, JobRunStatus status)
        {
            try { await live.PublishStatusAsync(new RunStatusEvent(runId, jobId, status.ToString(), DateTime.UtcNow)); }
            catch (Exception ex) { _log.LogWarning(ex, "Phát sự kiện trạng thái lỗi (bỏ qua), run {RunId}", runId); }
        }
        #endregion
    }
}