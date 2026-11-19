using ART.BE.BL.JobContext.Live;
using System.Diagnostics;

namespace ART.BE.JobRunner.Services
{
    /// Đo CPU/RAM/thread của process runner. Tính lại tối đa 2 giây một lần để số liệu không bị nhiễu.
    public sealed class ProcessSampler
    {
        private readonly Process _p = Process.GetCurrentProcess();
        private readonly object _lock = new();
        private TimeSpan _lastCpu;
        private DateTime _lastAt;
        private ProcessMetrics _cached = new(0, 0, 0);

        public ProcessSampler()
        {
            _p.Refresh();
            _lastCpu = _p.TotalProcessorTime;
            _lastAt = DateTime.UtcNow;
        }

        public ProcessMetrics Sample()
        {
            lock (_lock)
            {
                var now = DateTime.UtcNow;
                var wallMs = (now - _lastAt).TotalMilliseconds;
                if (wallMs < 2000) return _cached;

                _p.Refresh();
                var cpu = _p.TotalProcessorTime;
                var pct = (cpu - _lastCpu).TotalMilliseconds / (wallMs * Environment.ProcessorCount) * 100;

                _lastCpu = cpu;
                _lastAt = now;
                _cached = new ProcessMetrics(
                    Math.Round(Math.Clamp(pct, 0, 100), 1),
                    Math.Round(_p.WorkingSet64 / 1048576.0, 1),
                    _p.Threads.Count);
                return _cached;
            }
        }
    }
}