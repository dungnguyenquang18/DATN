using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ART.BE.BL.JobContext.Entities;
using ART.BE.BL.JobContext.Enums;
using ART.BE.BL.JobContext.Live;
using ART.BE.BL.JobContext.Services;
using ART.BE.DL;
using Microsoft.EntityFrameworkCore;
using StackExchange.Redis;

namespace ART.BE.IL.BackgroundJob
{
    /// <summary>
    /// Watchdog, hai việc:
    /// 1. Run đang Running/Cancelling mà key live trên Redis đã hết hạn => runner chết. Ghi Failed (hoặc Cancelled
    ///    nếu đang hủy), nhả khóa chống chạy chồng, và tạo run thử lại nếu job cấu hình retry.
    /// 2. Run kẹt ở Queued (publish lỗi, runner mất message...) => publish lại vào RabbitMQ.
    /// Chỉ instance giữ khóa leader trên Redis mới làm việc.
    /// </summary>
    public class JobWatchdogService(
        IServiceScopeFactory sf,
        IConnectionMultiplexer redis,
        ILogger<JobWatchdogService> logger) : BackgroundService
    {
        // Chỉnh bằng biến môi trường (.env). Runner chết được phát hiện sau khoảng: TTL key live + GRACE + INTERVAL.
        //   WATCHDOG_INTERVAL_SECONDS: bao lâu kiểm tra 1 lần (mặc định 5)
        //   WATCHDOG_GRACE_SECONDS: chờ thêm sau khi key live hết hạn, tránh báo nhầm (mặc định 5)
        private static readonly TimeSpan Interval = TimeSpan.FromSeconds(EnvSeconds("WATCHDOG_INTERVAL_SECONDS", 5));
        private static readonly TimeSpan LockTtl = TimeSpan.FromSeconds(Math.Max(20, Interval.TotalSeconds * 3));

        // Run vừa claim chưa kịp tạo key live: cho thêm thời gian = TTL key + dư
        private static readonly TimeSpan LiveGrace = TimeSpan.FromSeconds(RunLiveKeys.TtlSeconds + EnvSeconds("WATCHDOG_GRACE_SECONDS", 5));

        private static int EnvSeconds(string name, int fallback) =>
            int.TryParse(Environment.GetEnvironmentVariable(name), out var v) && v > 0 ? v : fallback;

        // Queued quá lâu mới coi là kẹt (run retry thì cộng thêm độ trễ retry)
        // WATCHDOG_QUEUED_STUCK_SECONDS (mặc định 30)
        private static readonly int QueuedGraceSeconds = EnvSeconds("WATCHDOG_QUEUED_STUCK_SECONDS", 30);
        private const int DEFAULT_RETRY_DELAY_SECONDS = 30;

        // Hàng đợi đầy thì run chờ lâu là bình thường: mỗi run chỉ publish lại tối đa mỗi 5 phút
        private static readonly TimeSpan RepublishEvery = TimeSpan.FromMinutes(5);

        private readonly Dictionary<long, DateTime> _republished = new();

        protected override async Task ExecuteAsync(CancellationToken st)
        {
            var leader = new RedisLeaderLock(redis, "job:watchdog:leader", LockTtl);
            var wasLeader = false;

            try
            {
                while (!st.IsCancellationRequested)
                {
                    try
                    {
                        var isLeader = await leader.TryAcquireAsync();
                        if (isLeader != wasLeader)
                        {
                            logger.LogInformation(isLeader ? "Watchdog: instance này là leader" : "Watchdog: mất vai trò leader");
                            wasLeader = isLeader;
                        }
                        if (isLeader) await TickAsync(st);
                    }
                    catch (OperationCanceledException) when (st.IsCancellationRequested) { break; }
                    catch (Exception ex) { logger.LogError(ex, "Watchdog: lỗi trong lượt kiểm tra"); }

                    try { await Task.Delay(Interval, st); }
                    catch (OperationCanceledException) { break; }
                }
            }
            finally
            {
                await leader.ReleaseAsync();
            }
        }

        private async Task TickAsync(CancellationToken ct)
        {
            using var scope = sf.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var live = scope.ServiceProvider.GetRequiredService<IRunLiveService>();
            var publisher = scope.ServiceProvider.GetRequiredService<IJobPublisher>();

            await MarkLostHostsAsync(db, ct);
            await RecoverDeadRunsAsync(db, live, ct);
            await RepublishStuckQueuedAsync(db, publisher, ct);
        }

        // ---------- 0. Host mất nhịp tim ----------

        // Runner gửi nhịp tim (LastPingAt) mỗi 5 giây. Host đang Running mà quá HOST_LOST_SECONDS (mặc định 20)
        // không có nhịp tim => tiến trình runner đã chết/mất mạng => LostConnect. Runner sống lại sẽ tự về Running.
        private static readonly int HostLostSeconds = EnvSeconds("HOST_LOST_SECONDS", 20);

        private async Task MarkLostHostsAsync(AppDbContext db, CancellationToken ct)
        {
            var now = DateTime.UtcNow;
            var limit = now.AddSeconds(-HostLostSeconds);
            var n = await db.Set<JobRunnerHost>()
                .Where(h => h.Status == JobRunnerHostStatus.Running
                            && (h.LastPingAt == null ? (h.StartedAt == null || h.StartedAt < limit) : h.LastPingAt < limit))
                .ExecuteUpdateAsync(s => s
                    .SetProperty(h => h.Status, JobRunnerHostStatus.LostConnect)
                    .SetProperty(h => h.Message, "Mất nhịp tim từ tiến trình runner")
                    .SetProperty(h => h.LastModifiedAt, now), ct);
            if (n > 0) logger.LogWarning("Watchdog: {Count} host mất kết nối (không có nhịp tim > {Sec}s)", n, HostLostSeconds);
        }

        // ---------- 1. Runner chết ----------

        private async Task RecoverDeadRunsAsync(AppDbContext db, IRunLiveService live, CancellationToken ct)
        {
            var cutoff = DateTime.UtcNow - LiveGrace;
            var suspects = await db.Set<JobRun>().AsNoTracking()
                .Include(r => r.Job)
                .Where(r => (r.Status == JobRunStatus.Running || r.Status == JobRunStatus.Cancelling)
                            && r.StartedAtUtc != null && r.StartedAtUtc < cutoff)
                .OrderBy(r => r.Id)
                .Take(100)
                .ToListAsync(ct);
            if (suspects.Count == 0) return;

            Dictionary<Guid, RunLiveState> alive;
            try { alive = await live.GetManyAsync(suspects.Select(r => r.GuidId)); }
            catch (Exception ex)
            {
                // Không đọc được Redis thì không biết run nào còn sống: tuyệt đối không kết luận "chết"
                logger.LogWarning(ex, "Watchdog: không đọc được Redis, bỏ qua lượt kiểm tra runner chết");
                return;
            }

            foreach (var run in suspects.Where(r => !alive.ContainsKey(r.GuidId)))
            {
                ct.ThrowIfCancellationRequested();
                await MarkDeadAsync(db, live, run, ct);
            }
        }

        private async Task MarkDeadAsync(AppDbContext db, IRunLiveService live, JobRun run, CancellationToken ct)
        {
            var wasCancelling = run.Status == JobRunStatus.Cancelling;
            var oldStatus = run.Status;
            var runnerId = run.RunnerId;
            var final = wasCancelling ? JobRunStatus.Cancelled : JobRunStatus.Failed;
            var error = wasCancelling
                ? "Runner mất kết nối khi đang hủy"
                : "Runner mất kết nối: không còn heartbeat (runner có thể đã bị tắt đột ngột)";
            var now = DateTime.UtcNow;

            // Có điều kiện: nếu runner kịp ghi kết quả (hoặc run đã đổi chủ) thì không ghi đè
            var written = await db.Set<JobRun>()
                .Where(r => r.Id == run.Id && r.Status == oldStatus && r.RunnerId == runnerId)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(r => r.Status, final)
                    .SetProperty(r => r.FinishedAtUtc, now)
                    .SetProperty(r => r.Error, error)
                    .SetProperty(r => r.ActiveLockKey, (Guid?)null), ct);
            if (written == 0) return;

            logger.LogWarning("Watchdog: run {RunId} (job {JobId}) mất heartbeat, runner {Runner} => {Status}",
                run.Id, run.JobId, runnerId, final);

            try { await live.RemoveAsync(run.GuidId); } catch { /* key đã hết hạn */ }
            await PublishStatusAsync(live, run.GuidId, run.Job.GuidId, final);

            await db.Set<Job>().Where(j => j.Id == run.JobId)
                .ExecuteUpdateAsync(s => s.SetProperty(j => j.LastRunAtUtc, now), ct);

            if (final == JobRunStatus.Failed) await CreateRetryAsync(db, live, run, ct);
        }

        /// Tạo run retry ở trạng thái Queued. Không publish ngay: sau độ trễ retry, bước "Queued kẹt" bên dưới sẽ publish.
        private async Task CreateRetryAsync(AppDbContext db, IRunLiveService live, JobRun failed, CancellationToken ct)
        {
            var job = failed.Job;
            if (job.MaxRetries <= 0 || failed.AttemptNo > job.MaxRetries) return;

            var retry = new JobRun
            {
                GuidId = Guid.NewGuid(),
                CreatedAt = DateTime.UtcNow,
                LastModifiedAt = DateTime.UtcNow,
                JobId = job.Id,
                Status = JobRunStatus.Queued,
                Trigger = JobRunTrigger.Retry,
                JobTypeSnapshot = failed.JobTypeSnapshot,
                PayloadSnapshotJson = failed.PayloadSnapshotJson,
                TimeoutSecondsSnapshot = failed.TimeoutSecondsSnapshot,
                RetryOfRunId = failed.Id,
                AttemptNo = failed.AttemptNo + 1,
                ActiveLockKey = job.AllowConcurrent ? null : job.GuidId
            };
            db.Set<JobRun>().Add(retry);

            try { await db.SaveChangesAsync(ct); }
            catch (DbUpdateException)
            {
                db.Entry(retry).State = EntityState.Detached;    // tránh SaveChanges lần sau thử lưu lại
                logger.LogInformation("Watchdog: job {JobId} đã có run khác, bỏ qua retry", job.Id);
                return;
            }

            logger.LogInformation("Watchdog: tạo run retry {RunId} (lần {Attempt}) cho job {JobId}", retry.Id, retry.AttemptNo, job.Id);
            await PublishStatusAsync(live, retry.GuidId, job.GuidId, JobRunStatus.Queued);
        }

        // ---------- 2. Queued kẹt ----------

        private async Task RepublishStuckQueuedAsync(AppDbContext db, IJobPublisher publisher, CancellationToken ct)
        {
            var now = DateTime.UtcNow;
            var queued = await db.Set<JobRun>().AsNoTracking()
                .Include(r => r.Job)
                .Where(r => r.Status == JobRunStatus.Queued)
                .OrderBy(r => r.Id)
                .Take(200)
                .ToListAsync(ct);

            // Dọn bảng nhớ: chỉ giữ run còn Queued
            var queuedIds = queued.Select(r => r.Id).ToHashSet();
            foreach (var id in _republished.Keys.Where(k => !queuedIds.Contains(k)).ToList())
                _republished.Remove(id);

            // Run đã quá hạn mà vẫn Queued
            var overdue = queued.Where(run =>
            {
                var retryDelay = run.Trigger == JobRunTrigger.Retry
                    ? (run.Job.RetryDelaySeconds > 0 ? run.Job.RetryDelaySeconds : DEFAULT_RETRY_DELAY_SECONDS)
                    : 0;
                return now >= run.CreatedAt.AddSeconds(retryDelay + QueuedGraceSeconds);
            }).ToList();
            if (overdue.Count == 0) return;

            // Queue còn đủ message cho các run này => chúng vẫn đang chờ (runner tắt hoặc đang bận), không mất => không gửi lại
            int pending;
            try { pending = await publisher.GetPendingStartCountAsync(ct); }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Watchdog: không đọc được số message trong RabbitMQ, bỏ qua lượt kiểm tra Queued kẹt");
                return;
            }
            if (pending >= overdue.Count) return;

            foreach (var run in overdue)
            {
                if (_republished.TryGetValue(run.Id, out var last) && now - last < RepublishEvery) continue;

                try
                {
                    // Trùng message cũng không sao: runner claim có điều kiện nên chỉ một lần được chạy
                    await publisher.PublishStartAsync(run.Id, ct);
                    _republished[run.Id] = now;
                    logger.LogWarning("Watchdog: run {RunId} kẹt ở Queued từ {CreatedAt:u} (queue chỉ còn {Pending} message cho {Overdue} run), đã publish lại",
                        run.Id, run.CreatedAt, pending, overdue.Count);
                }
                catch (Exception ex)
                {
                    logger.LogError(ex, "Watchdog: publish lại run {RunId} lỗi", run.Id);
                }
            }
        }

        private async Task PublishStatusAsync(IRunLiveService live, Guid runId, Guid jobId, JobRunStatus status)
        {
            try { await live.PublishStatusAsync(new RunStatusEvent(runId, jobId, status.ToString(), DateTime.UtcNow)); }
            catch (Exception ex) { logger.LogWarning(ex, "Phát sự kiện trạng thái lỗi (bỏ qua), run {RunId}", runId); }
        }
    }
}
