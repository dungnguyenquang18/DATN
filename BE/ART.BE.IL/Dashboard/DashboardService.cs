using ART.BE.IL.Traffic;
using ART.BE.BL.IdentityContext.Entities;
using ART.BE.BL.JobContext.Entities;
using ART.BE.BL.JobContext.Enums;
using ART.BE.BL.SystemContext.DTOs;
using ART.BE.BL.SystemContext.Entities;
using ART.BE.BL.SystemContext.Services;
using ART.BE.BL.SystemContext.Utils;
using ART.BE.DL;
using ART.BE.IL.BackgroundJob;
using Microsoft.EntityFrameworkCore;
using System.Diagnostics;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text.Json;

namespace ART.BE.IL.Dashboard
{
    public sealed class DashboardService(AppDbContext db, TrafficStats traffic) : IDashboardService
    {
        // CPU là % giữa hai lần đo liên tiếp nên collector phải dùng chung giữa các request
        private static readonly HostMetricsCollector Collector = new();

        private static int Days(string range) => range switch { "7d" => 7, "30d" => 30, "12m" => 365, _ => 0 };

        public async Task<SystemStatusDto> GetSystemAsync()
        {
            var m = Collector.Collect();
            var raw = await db.Set<Setting>().AsNoTracking().Where(s => s.Key == DashboardConfigKeys.PING_TARGETS)
                .Select(s => s.Value).FirstOrDefaultAsync();
            var pings = await Task.WhenAll(ParseTargets(raw).Select(PingAsync));

            return new SystemStatusDto(
                m.Machine, m.CpuPercent,
                m.MemTotalBytes is > 0 && m.MemAvailableBytes != null
                    ? Math.Round(100d * (m.MemTotalBytes.Value - m.MemAvailableBytes.Value) / m.MemTotalBytes.Value, 1) : (double?)null,
                m.DiskTotalBytes is > 0 && m.DiskFreeBytes != null
                    ? Math.Round(100d * m.DiskFreeBytes.Value / m.DiskTotalBytes.Value, 1) : (double?)null,
                pings);
        }

        private sealed record PingTarget(string? Name, string? Host, int? Port);

        /// <summary>PING_TARGETS là mảng JSON [{ "name": "...", "host": "...", "port": 5432 }]; JSON sai thì bỏ qua</summary>
        private static List<PingTarget> ParseTargets(string? json)
        {
            if (string.IsNullOrWhiteSpace(json)) return [];
            try
            {
                return (JsonSerializer.Deserialize<List<PingTarget>>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? [])
                    .Where(t => !string.IsNullOrWhiteSpace(t.Host)).Take(20).ToList();
            }
            catch (JsonException) { return []; }
        }

        /// <summary>Có port: đo thời gian kết nối TCP; không có port: ping ICMP. Ms = null nếu không đo được</summary>
        private static async Task<PingResult> PingAsync(PingTarget t)
        {
            var name = string.IsNullOrWhiteSpace(t.Name) ? t.Host! : t.Name;
            try
            {
                var sw = Stopwatch.StartNew();
                if (t.Port is > 0)
                {
                    using var cts = new CancellationTokenSource(2000);
                    using var tcp = new TcpClient();
                    await tcp.ConnectAsync(t.Host!, t.Port.Value, cts.Token);
                    return new PingResult(name, sw.ElapsedMilliseconds);
                }

                using var ping = new Ping();
                var reply = await ping.SendPingAsync(t.Host!, 2000);
                return new PingResult(name, reply.Status == IPStatus.Success ? reply.RoundtripTime : null);
            }
            catch
            {
                return new PingResult(name, null);
            }
        }

        public async Task<DashboardCountsDto> GetCountsAsync(string range, int tz)
        {
            var days = Days(range);
            var series = days == 0 ? await traffic.GetHourlyAsync(24) : await traffic.GetLocalDailyAsync(Math.Min(days, 30), tz);
            return new DashboardCountsDto(
                series.Sum(b => b.Page + b.Api),
                series.Sum(b => b.S5),
                await db.Set<User>().CountAsync(),
                await db.Set<JobRun>().CountAsync(r => r.Status == JobRunStatus.Running));
        }

        public async Task<DashboardTrafficDto> GetTrafficAsync(string range, int tz)
        {
            var days = Days(range);
            string bucket;
            List<TrafficStats.Bucket> src;
            if (days == 0) { bucket = "hour"; src = await traffic.GetHourlyAsync(24); }
            else if (range == "12m") { bucket = "month"; src = await traffic.GetLocalMonthlyAsync(12, tz); }
            else { bucket = "day"; src = await traffic.GetLocalDailyAsync(days, tz); }
            var series = src.Select(b => new TrafficPoint(b.TsUtc, b.Visits)).ToList();

            // Số liệu IP chỉ giữ 35 ngày nên khoảng 12 tháng lấy 30 ngày gần nhất
            var span = days == 0 ? 1 : Math.Min(days, 30);
            var visits = (await traffic.GetTopAsync("ipv", 100, span)).ToDictionary(x => x.Key, x => x.Count);
            var topIps = (await traffic.GetTopAsync("ip", 5, span))
                .Select(x => new TopIpDto(x.Key, x.Count, visits.GetValueOrDefault(x.Key))).ToList();
            return new DashboardTrafficDto(bucket, series, topIps);
        }
    }
}
