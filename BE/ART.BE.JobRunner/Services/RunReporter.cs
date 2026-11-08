using ART.BE.BL.JobContext.Live;

namespace ART.BE.JobRunner.Services
{
    public sealed class RunReporter(
        IRunLiveService live,
        ProcessSampler sampler,
        ILogger logger,
        RunLogWriter runLog,
        Guid runId,
        Guid jobId,
        string runnerId) : IRunReporter
    {
        private readonly object _lock = new();
        private string? _message;
        private Dictionary<string, double>? _metrics;
        private long _lastPushTicks;
        private string? _lastLoggedMessage;

        public void Log(string message) => runLog.Info(message);

        public void LogError(string message) => runLog.Error(message);

        public async Task ReportAsync(string? message, IDictionary<string, double>? metrics = null)
        {
            lock (_lock)
            {
                _message = message;
                if (metrics is not null) _metrics = new Dictionary<string, double>(metrics);
            }

            // Throttle: tối đa 1 lần ghi mỗi giây; giá trị mới nhất vẫn được heartbeat ghi ở lần kế tiếp
            if (Environment.TickCount64 - Interlocked.Read(ref _lastPushTicks) < 1000) return;
            await PushAsync();
        }

        public async Task PushAsync()
        {
            Interlocked.Exchange(ref _lastPushTicks, Environment.TickCount64);

            string? message;
            Dictionary<string, double>? metrics;
            lock (_lock)
            {
                message = _message;
                metrics = _metrics is null ? null : new Dictionary<string, double>(_metrics);
            }

            // Message trạng thái mới thì ghi luôn vào log (đã bị throttle 1 lần/giây ở ReportAsync)
            if (message is not null && message != _lastLoggedMessage)
            {
                _lastLoggedMessage = message;
                runLog.Info(message);
            }

            try
            {
                await live.SetAsync(new RunLiveState(
                    runId, jobId, runnerId, message, metrics, sampler.Sample(), DateTime.UtcNow));
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Ghi trạng thái live lỗi (bỏ qua), run {RunId}", runId);
            }
        }

        /// Heartbeat: ghi lại định kỳ để gia hạn TTL. Key hết hạn nghĩa là runner đã chết.
        public async Task RunHeartbeatAsync(CancellationToken ct)
        {
            using var timer = new PeriodicTimer(TimeSpan.FromSeconds(RunLiveKeys.HeartbeatSeconds));
            try
            {
                while (await timer.WaitForNextTickAsync(ct))
                    await PushAsync();
            }
            catch (OperationCanceledException) { }
        }
    }
}