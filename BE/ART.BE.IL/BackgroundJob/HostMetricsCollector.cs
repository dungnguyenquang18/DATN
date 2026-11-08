using ART.BE.BL.JobContext.DTOs;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;

namespace ART.BE.IL.BackgroundJob
{
    /// <summary>
    /// Đo thông số máy chạy runner (CPU, RAM, ổ đĩa) không cần thư viện ngoài, chạy trên Windows và Linux.
    /// CPU là phần trăm tính giữa hai lần gọi Collect() liên tiếp nên lần gọi đầu tiên chưa có số CPU.
    /// Mọi lỗi đo đều trả null cho trường đó, không bao giờ ném ngoại lệ.
    /// </summary>
    public sealed class HostMetricsCollector
    {
        private (ulong idle, ulong total)? _lastCpu;
        private (TimeSpan cpu, DateTime at)? _lastProc;

        public HostMetricsDto Collect()
        {
            var now = DateTime.UtcNow;
            var dto = new HostMetricsDto
            {
                Machine = Environment.MachineName,
                Os = RuntimeInformation.OSDescription,
                Runtime = RuntimeInformation.FrameworkDescription,
                Cores = Environment.ProcessorCount,
                SampledAtUtc = now
            };

            try
            {
                using var p = Process.GetCurrentProcess();
                dto.ProcessMemBytes = p.WorkingSet64;
                dto.ProcessThreads = p.Threads.Count;
                dto.ProcessStartUtc = p.StartTime.ToUniversalTime();

                var cpu = p.TotalProcessorTime;
                if (_lastProc is { } last)
                {
                    var wall = (now - last.at).TotalMilliseconds;
                    if (wall > 0)
                        dto.ProcessCpuPercent = Clamp((cpu - last.cpu).TotalMilliseconds / (wall * Environment.ProcessorCount) * 100);
                }
                _lastProc = (cpu, now);
            }
            catch { }

            try { dto.CpuPercent = SystemCpu(); } catch { }
            try { (dto.MemTotalBytes, dto.MemAvailableBytes) = SystemMemory(); } catch { }

            try
            {
                var path = JobLogStore.Root;
                var full = Path.GetFullPath(path);
                var drive = new DriveInfo(Path.GetPathRoot(full)!);
                dto.DiskPath = full;
                dto.DiskTotalBytes = drive.TotalSize;
                dto.DiskFreeBytes = drive.AvailableFreeSpace;
            }
            catch { }

            return dto;
        }

        private static double Clamp(double v) => Math.Round(Math.Min(100, Math.Max(0, v)), 1);

        // ---------------- CPU toàn máy ----------------
        private double? SystemCpu()
        {
            ulong idle, total;
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Linux))
            {
                // dòng đầu /proc/stat: cpu user nice system idle iowait irq softirq steal ...
                var first = File.ReadLines("/proc/stat").First();
                var parts = first.Split(' ', StringSplitOptions.RemoveEmptyEntries).Skip(1).Select(ulong.Parse).ToArray();
                idle = parts[3] + (parts.Length > 4 ? parts[4] : 0);
                total = parts.Aggregate(0UL, (a, b) => a + b);
            }
            else if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            {
                if (!GetSystemTimes(out var i, out var k, out var u)) return null;
                idle = i.ToUInt64();
                total = k.ToUInt64() + u.ToUInt64();          // kernel đã gồm cả idle
            }
            else return null;

            double? result = null;
            if (_lastCpu is { } last && total > last.total)
            {
                var dTotal = total - last.total;
                var dIdle = idle - last.idle;
                result = Clamp((1.0 - (double)dIdle / dTotal) * 100);
            }
            _lastCpu = (idle, total);
            return result;
        }

        // ---------------- RAM toàn máy ----------------
        private static (long? total, long? available) SystemMemory()
        {
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Linux))
            {
                long? total = null, avail = null;
                foreach (var line in File.ReadLines("/proc/meminfo"))
                {
                    if (line.StartsWith("MemTotal:")) total = KbToBytes(line);
                    else if (line.StartsWith("MemAvailable:")) avail = KbToBytes(line);
                    if (total != null && avail != null) break;
                }
                return (total, avail);
            }

            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            {
                var m = new MEMORYSTATUSEX();
                if (GlobalMemoryStatusEx(m)) return ((long)m.ullTotalPhys, (long)m.ullAvailPhys);
            }

            return (GC.GetGCMemoryInfo().TotalAvailableMemoryBytes, null);
        }

        private static long KbToBytes(string line)
        {
            var num = line.Split(':', 2)[1].Trim().Split(' ')[0];
            return long.Parse(num, CultureInfo.InvariantCulture) * 1024;
        }

        // ---------------- P/Invoke (Windows) ----------------
        [StructLayout(LayoutKind.Sequential)]
        private struct FILETIME
        {
            public uint Low;
            public uint High;
            public ulong ToUInt64() => ((ulong)High << 32) | Low;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
        private class MEMORYSTATUSEX
        {
            public uint dwLength = (uint)Marshal.SizeOf(typeof(MEMORYSTATUSEX));
            public uint dwMemoryLoad;
            public ulong ullTotalPhys;
            public ulong ullAvailPhys;
            public ulong ullTotalPageFile;
            public ulong ullAvailPageFile;
            public ulong ullTotalVirtual;
            public ulong ullAvailVirtual;
            public ulong ullAvailExtendedVirtual;
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetSystemTimes(out FILETIME idle, out FILETIME kernel, out FILETIME user);

        [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GlobalMemoryStatusEx([In, Out] MEMORYSTATUSEX lpBuffer);
    }
}
