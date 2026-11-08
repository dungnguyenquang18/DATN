using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ART.BE.BL.JobContext.Entities;
using ART.BE.BL.JobContext.Enums;
using ART.BE.BL.JobContext.Services;
using ART.BE.DL;
using Microsoft.EntityFrameworkCore;
using StackExchange.Redis;

namespace ART.BE.IL.BackgroundJob
{
    /// <summary>
    /// Scheduler: đến giờ cron thì tạo run mới cho job. Chỉ instance giữ khóa leader trên Redis mới làm việc,
    /// nên chạy nhiều instance App cũng không bị tạo run trùng.
    /// </summary>
    public class JobSchedulerService(
        IServiceScopeFactory sf,
        IConnectionMultiplexer redis,
        ILogger<JobSchedulerService> logger) : BackgroundService
    {
        private static readonly TimeSpan Tick = TimeSpan.FromSeconds(5);
        private static readonly TimeSpan LockTtl = TimeSpan.FromSeconds(20);

        // Trễ quá ngưỡng này (App/Redis tắt lâu) thì bỏ lần chạy đó, không chạy bù
        private const int MISFIRE_GRACE_SECONDS = 120;

        private readonly HashSet<long> _badCronLogged = new();

        protected override async Task ExecuteAsync(CancellationToken st)
        {
            var leader = new RedisLeaderLock(redis, "job:scheduler:leader", LockTtl);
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
                            logger.LogInformation(isLeader ? "Scheduler: instance này là leader" : "Scheduler: mất vai trò leader");
                            wasLeader = isLeader;
                        }
                        if (isLeader) await TickAsync(st);
                    }
                    catch (OperationCanceledException) when (st.IsCancellationRequested) { break; }
                    catch (Exception ex) { logger.LogError(ex, "Scheduler: lỗi trong lượt kiểm tra"); }

                    try { await Task.Delay(Tick, st); }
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
            var jobService = scope.ServiceProvider.GetRequiredService<IJobService>();
            var now = DateTime.UtcNow;

            // 1. Job bật cron nhưng chưa có NextRunAtUtc (job cũ, hoặc vừa được bật): tính lần chạy đầu tiên
            var uninitialized = await db.Set<Job>().AsNoTracking()
                .Where(j => j.IsEnabled && j.CronExpression != null && j.CronExpression != "" && j.NextRunAtUtc == null)
                .Select(j => new { j.Id, j.CronExpression })
                .ToListAsync(ct);

            foreach (var j in uninitialized)
            {
                if (!TryGetNext(j.Id, j.CronExpression!, now, out var next) || next is null) continue;
                await db.Set<Job>()
                    .Where(x => x.Id == j.Id && x.NextRunAtUtc == null)
                    .ExecuteUpdateAsync(s => s.SetProperty(x => x.NextRunAtUtc, next), ct);
            }

            // 2. Job đến hạn
            var due = await db.Set<Job>().AsNoTracking()
                .Where(j => j.IsEnabled && j.CronExpression != null && j.CronExpression != ""
                            && j.NextRunAtUtc != null && j.NextRunAtUtc <= now)
                .Select(j => new { j.Id, j.CronExpression, j.NextRunAtUtc })
                .ToListAsync(ct);

            foreach (var j in due)
            {
                DateTime? next = null;
                if (!TryGetNext(j.Id, j.CronExpression!, now, out next)) next = null;

                // Chiếm lần chạy này bằng cách dời NextRunAtUtc (điều kiện = giá trị cũ): chỉ 1 nơi thắng
                var oldNext = j.NextRunAtUtc;
                var claimed = await db.Set<Job>()
                    .Where(x => x.Id == j.Id && x.NextRunAtUtc == oldNext)
                    .ExecuteUpdateAsync(s => s.SetProperty(x => x.NextRunAtUtc, next), ct);
                if (claimed == 0) continue;

                var late = now - oldNext!.Value;
                if (late.TotalSeconds > MISFIRE_GRACE_SECONDS)
                {
                    logger.LogWarning("Scheduler: job {JobId} trễ {Late:N0}s so với lịch, bỏ lần chạy này", j.Id, late.TotalSeconds);
                    continue;
                }

                // Run cũ vẫn đang chờ runner nhận: không tạo thêm, tránh hàng đợi dồn đống
                var hasWaiting = await db.Set<JobRun>().AsNoTracking()
                    .AnyAsync(r => r.JobId == j.Id && r.Status == JobRunStatus.Queued, ct);
                if (hasWaiting)
                {
                    logger.LogInformation("Scheduler: job {JobId} đến giờ nhưng còn run đang chờ (Queued), bỏ qua lần này", j.Id);
                    continue;
                }

                var runId = await jobService.StartRunAsync(j.Id, JobRunTrigger.Schedule);
                if (runId is null)
                    logger.LogInformation("Scheduler: job {JobId} không tạo được run (đang chạy hoặc đã bị xóa), bỏ qua", j.Id);
                else
                    logger.LogInformation("Scheduler: job {JobId} đến giờ, tạo run {RunId}", j.Id, runId);
            }
        }

        /// Cron hỏng (dữ liệu cũ): ghi log 1 lần rồi bỏ qua job đó, không làm hỏng cả vòng lặp
        private bool TryGetNext(long jobId, string cron, DateTime from, out DateTime? next)
        {
            try
            {
                next = CronHelper.GetNextUtc(cron, from);
                return true;
            }
            catch (Exception ex)
            {
                next = null;
                if (_badCronLogged.Add(jobId))
                    logger.LogWarning("Scheduler: job {JobId} có cron không hợp lệ '{Cron}': {Error}", jobId, cron, ex.Message);
                return false;
            }
        }
    }
}
