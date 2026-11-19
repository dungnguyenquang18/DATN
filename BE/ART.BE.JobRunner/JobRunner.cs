using ART.BE.BL.JobContext.Entities;
using ART.BE.BL.JobContext.Enums;
using ART.BE.BL.JobContext.Live;
using ART.BE.BL.JobContext.Services;
using ART.BE.BL.JobContext.Worker;
using ART.BE.DL;
using ART.BE.IL.BackgroundJob;
using ART.BE.IL.BackgroundJob.Worker;
using ART.BE.JobRunner.Services;
using Microsoft.EntityFrameworkCore;
using System.Collections.Concurrent;

namespace ART.BE.JobRunner
{
    public class JobRunner(
        IServiceScopeFactory sf,
        IJobPublisher publisher,
        IRunLiveService live,
        ProcessSampler sampler,
        ILogger<JobRunner> logger)
    {
        private const int SLOTS = 8;
        private readonly SemaphoreSlim _slots = new(SLOTS);
        private volatile bool _stopping;
        private int _held;          // số slot đang bị giữ khi dừng; Resume() trả lại để nhận job tiếp
        private readonly string _host = $"{Environment.MachineName}-{Guid.NewGuid():N}"[..20];
        private readonly ConcurrentDictionary<long, CancellationTokenSource> _running = new();

        private const int DEFAULT_RETRY_DELAY_SECONDS = 30;

        /// Chờ slot rỗng, claim run (Queued -> Running), rồi chạy nền. Xong hàm là có thể ack message.
        public async Task StartAsync(long runId, CancellationToken ct)
        {
            await _slots.WaitAsync(ct);

            // Runner đang dừng: không nhận thêm. Message chưa ack sẽ được giao cho runner khác.
            if (_stopping)
            {
                _slots.Release();
                throw new OperationCanceledException();
            }

            try
            {
                using var scope = sf.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

                // Claim có điều kiện: chỉ 1 runner lấy được, run đã bị hủy/đã có người lấy thì bỏ qua
                var logPath = JobLogStore.NewRelativePath(runId, DateTime.UtcNow);
                var claimed = await db.Set<JobRun>()
                    .Where(r => r.Id == runId && r.Status == JobRunStatus.Queued)
                    .ExecuteUpdateAsync(s => s
                        .SetProperty(r => r.Status, JobRunStatus.Running)
                        .SetProperty(r => r.StartedAtUtc, DateTime.UtcNow)
                        .SetProperty(r => r.RunnerId, _host)
                        .SetProperty(r => r.LogPath, logPath), ct);

                if (claimed == 0)
                {
                    _slots.Release();
                    return;
                }

                logger.LogInformation("Run {RunId} đã được claim bởi {Host}", runId, _host);
            }
            catch
            {
                _slots.Release();
                throw;
            }

            var cts = new CancellationTokenSource();
            _running[runId] = cts;
            if (_stopping) cts.Cancel();     // lệnh dừng đến ngay giữa lúc claim và đăng ký

            _ = Task.Run(async () =>
            {
                try { await RunAsync(runId, cts); }
                catch (Exception ex) { logger.LogError(ex, "Run {RunId} crashed", runId); }
                finally
                {
                    _running.TryRemove(runId, out _);
                    cts.Dispose();
                    _slots.Release();
                }
            });
        }

        public void Cancel(long runId)
        {
            if (_running.TryGetValue(runId, out var cts))
            {
                try { cts.Cancel(); } catch (ObjectDisposedException) { }
            }
        }

        /// Dừng êm: hủy mọi run đang chạy rồi chờ chúng ghi xong kết quả (Cancelled) trước khi thoát.
        /// Run nào chưa kịp ghi thì để Watchdog dọn (mất heartbeat => Failed).
        public async Task StopAsync(TimeSpan timeout)
        {
            _stopping = true;

            var active = _running.Count;
            if (active > 0) logger.LogInformation("Runner đang dừng: hủy {Count} run đang chạy", active);
            foreach (var runId in _running.Keys) Cancel(runId);

            // Slot chỉ được trả sau khi RunAsync kết thúc (đã ghi DB). Lấy lại đủ SLOTS slot = không còn run nào.
            var deadline = DateTime.UtcNow + timeout;
            while (_held < SLOTS)
            {
                var left = deadline - DateTime.UtcNow;
                if (left <= TimeSpan.Zero || !await _slots.WaitAsync(left))
                {
                    logger.LogWarning("Hết thời gian chờ dừng runner, vẫn còn run chưa kết thúc (Watchdog sẽ xử lý)");
                    return;
                }
                _held++;
            }
        }

        /// Cho phép nhận job trở lại sau khi dừng (host được bật lại).
        public void Resume()
        {
            var n = _held;
            _held = 0;
            _stopping = false;
            if (n > 0) _slots.Release(n);
            logger.LogInformation("Runner tiếp tục nhận job");
        }

        /// Đóng file log và (nếu có cấu hình MinIO/S3) đẩy lên bucket. Làm trước khi ghi trạng thái cuối để App
        /// thấy run xong là đã có log trên S3. Lỗi upload không ảnh hưởng run: file cục bộ vẫn còn.
        private async Task FinalizeLogAsync(RunLogWriter runLog, string logPath)
        {
            runLog.Dispose();
            if (!S3LogStorage.Enabled) return;
            try
            {
                var full = JobLogStore.ResolveFullPath(logPath);
                if (full is null || !File.Exists(full)) return;

                // Ngắn hơn thời gian Watchdog chờ key live hết hạn (heartbeat đã dừng) để không bị báo nhầm là runner chết
                using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
                await S3LogStorage.UploadAsync(logPath, full, cts.Token);
                if (!S3LogStorage.KeepLocal) File.Delete(full);
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Không đẩy được log lên S3, giữ file cục bộ ({Path})", logPath);
            }
        }

        private async Task RunAsync(long runId, CancellationTokenSource cts)
        {
            using var scope = sf.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            var run = await db.Set<JobRun>().AsNoTracking()
                .Include(r => r.Job).FirstAsync(r => r.Id == runId);
            var job = run.Job;

            var logPath = run.LogPath ?? JobLogStore.NewRelativePath(runId, DateTime.UtcNow);
            using var runLog = new RunLogWriter(logPath, logger);
            var reporter = new RunReporter(live, sampler, logger, runLog, run.GuidId, job.GuidId, _host);

            // Lệnh hủy đến trước khi runner đăng ký cts
            if (run.Status == JobRunStatus.Cancelling) cts.Cancel();

            using var execCts = CancellationTokenSource.CreateLinkedTokenSource(cts.Token);
            if (run.TimeoutSecondsSnapshot is > 0)
                execCts.CancelAfter(TimeSpan.FromSeconds(run.TimeoutSecondsSnapshot.Value));

            logger.LogInformation("Run {RunId} bắt đầu, worker {Worker}", runId, run.JobTypeSnapshot);
            runLog.Info($"Bắt đầu chạy: worker {run.JobTypeSnapshot}, lần chạy thứ {run.AttemptNo}, runner {_host}" +
                        (run.TimeoutSecondsSnapshot is > 0 ? $", timeout {run.TimeoutSecondsSnapshot}s" : ", không giới hạn thời gian"));

            // Tạo key live ngay + báo UI: đã chạy
            await reporter.PushAsync();
            await PublishStatusAsync(run.GuidId, job.GuidId, JobRunStatus.Running);

            using var hbCts = new CancellationTokenSource();
            var heartbeat = reporter.RunHeartbeatAsync(hbCts.Token);

            JobRunStatus final;
            string? error = null;

            try
            {
                var worker = scope.ServiceProvider.GetServices<IWorker>()
                    .FirstOrDefault(w => w.Name == run.JobTypeSnapshot)
                    ?? throw new InvalidOperationException($"Worker '{run.JobTypeSnapshot}' chưa đăng ký");

                await worker.RunAsync(new RunContext(run.PayloadSnapshotJson, reporter), execCts.Token);
                final = JobRunStatus.Succeeded;
                runLog.Info("Worker chạy xong");
            }
            catch (OperationCanceledException) when (execCts.IsCancellationRequested)
            {
                // cts bị hủy => người dùng stop; chỉ execCts bị hủy => timeout
                final = cts.IsCancellationRequested ? JobRunStatus.Cancelled : JobRunStatus.TimedOut;
                if (final == JobRunStatus.TimedOut) error = "Hết thời gian chạy";
                else if (_stopping) error = "Runner đã dừng nên run bị hủy";

                if (final == JobRunStatus.TimedOut) runLog.Warn($"Quá thời gian cho phép ({run.TimeoutSecondsSnapshot}s), đã dừng worker");
                else runLog.Warn(_stopping ? "Runner đang dừng, run bị hủy" : "Run bị hủy theo yêu cầu");
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Run {RunId} failed", runId);
                final = JobRunStatus.Failed;
                error = ex.ToString();
                runLog.Error($"Worker bị lỗi: {error}");          // log đầy đủ, không cắt
                if (error.Length > 4000) error = error[..4000];
            }
            finally
            {
                hbCts.Cancel();          // dừng heartbeat trước khi ghi kết quả
                await heartbeat;
            }

            logger.LogInformation("Run {RunId} kết thúc: {Status}", runId, final);
            runLog.Info($"Kết thúc: {final}");
            await FinalizeLogAsync(runLog, logPath);       // đóng file + đẩy lên S3 TRƯỚC khi báo run đã xong

            var now = DateTime.UtcNow;
            var written = await db.Set<JobRun>()
                .Where(r => r.Id == runId && r.RunnerId == _host &&
                            (r.Status == JobRunStatus.Running || r.Status == JobRunStatus.Cancelling))
                .ExecuteUpdateAsync(s => s
                    .SetProperty(r => r.Status, final)
                    .SetProperty(r => r.FinishedAtUtc, now)
                    .SetProperty(r => r.Error, error)
                    .SetProperty(r => r.ActiveLockKey, (Guid?)null));   // BẮT BUỘC để job chạy lại được

            // DB đã ghi xong mới xóa key live và báo UI
            try { await live.RemoveAsync(run.GuidId); }
            catch (Exception ex) { logger.LogWarning(ex, "Xóa key live lỗi, run {RunId}", runId); }

            if (written == 0)
            {
                logger.LogWarning("Run {RunId}: mất quyền sở hữu, bỏ qua ghi kết quả", runId);
                return;
            }

            await PublishStatusAsync(run.GuidId, job.GuidId, final);

            await db.Set<Job>().Where(j => j.Id == run.JobId)
                .ExecuteUpdateAsync(s => s.SetProperty(j => j.LastRunAtUtc, now));

            if (final == JobRunStatus.Failed) await RetryAsync(db, run);
        }

        private async Task RetryAsync(AppDbContext db, JobRun failed)
        {
            var job = failed.Job;
            if (job.MaxRetries <= 0 || failed.AttemptNo > job.MaxRetries) return;

            var retry = new JobRun
            {
                GuidId = Guid.NewGuid(),
                CreatedAt = DateTime.UtcNow,           // DbContext của runner không có interceptor tự gán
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

            try { await db.SaveChangesAsync(); }
            catch (DbUpdateException)
            {
                logger.LogInformation("Job {JobId}: đã có run khác, bỏ qua retry", job.Id);
                return;
            }

            await PublishStatusAsync(retry.GuidId, job.GuidId, JobRunStatus.Queued);

            var delay = TimeSpan.FromSeconds(job.RetryDelaySeconds > 0 ? job.RetryDelaySeconds : DEFAULT_RETRY_DELAY_SECONDS);
            var retryRunId = retry.Id;

            // Không giữ slot trong lúc chờ. Runner tắt giữa chừng thì run ở Queued sẽ được Watchdog publish lại.
            _ = Task.Run(async () =>
            {
                try
                {
                    await Task.Delay(delay);
                    await publisher.PublishStartAsync(retryRunId);
                }
                catch (Exception ex) { logger.LogError(ex, "Publish retry lỗi, run {RunId}", retryRunId); }
            });
        }

        private async Task PublishStatusAsync(Guid runId, Guid jobId, JobRunStatus status)
        {
            try { await live.PublishStatusAsync(new RunStatusEvent(runId, jobId, status.ToString(), DateTime.UtcNow)); }
            catch (Exception ex) { logger.LogWarning(ex, "Phát sự kiện trạng thái lỗi (bỏ qua), run {RunId}", runId); }
        }
    }
}