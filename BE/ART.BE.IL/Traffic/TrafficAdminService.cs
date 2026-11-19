using ART.BE.BL.SystemContext.DTOs;
using ART.BE.BL.SystemContext.Entities;
using ART.BE.BL.SystemContext.Services;
using ART.BE.BL.SystemContext.Utils;
using ART.BE.DL;
using ART.BE.Shared.DTOs;
using ART.BE.Shared.Exceptions;
using Microsoft.EntityFrameworkCore;
using System.Net;

namespace ART.BE.IL.Traffic
{
    public sealed class TrafficAdminService(
        TrafficStats stats, IpBlockService blocks, TrafficConfigProvider configs,
        AppDbContext db, ISettingService settings) : ITrafficAdminService
    {
        private static int Span(string range) => range switch { "7d" => 7, "30d" => 30, _ => 1 };

        private static Paginated<T> Page<T>(IEnumerable<T> all, int pageIndex, int pageSize)
        {
            var list = all.ToList();
            pageSize = Math.Clamp(pageSize, 5, 200);
            var totalPages = Math.Max(1, (int)Math.Ceiling(list.Count / (double)pageSize));
            pageIndex = Math.Clamp(pageIndex, 1, totalPages);
            return new Paginated<T>
            {
                Items = list.Skip((pageIndex - 1) * pageSize).Take(pageSize).ToList(),
                TotalItems = list.Count, PageIndex = pageIndex, PageSize = pageSize
            };
        }

        public async Task<Paginated<TrafficIpRow>> GetTopIpsAsync(string range, string? q, int pageIndex, int pageSize, string? myIp)
        {
            var span = Span(range);
            var requests = (await stats.GetTopAsync("ip", 2000, span, 1000)).ToDictionary(x => x.Key, x => x.Count);
            var visits = (await stats.GetTopAsync("ipv", 2000, span, 1000)).ToDictionary(x => x.Key, x => x.Count);
            var blocked = (await stats.GetTopAsync("ipb", 2000, span, 1000)).ToDictionary(x => x.Key, x => x.Count);

            var now = DateTime.UtcNow;
            var blockedNow = (await db.Set<BlockedIp>().AsNoTracking()
                .Where(b => b.ExpiresAtUtc == null || b.ExpiresAtUtc > now).Select(b => b.Ip).ToListAsync()).ToHashSet();
            var cfg = await configs.GetAsync();

            var rows = requests.Keys.Concat(blocked.Keys).Distinct().Select(ip => new TrafficIpRow(
                ip, visits.GetValueOrDefault(ip), requests.GetValueOrDefault(ip), blocked.GetValueOrDefault(ip),
                blockedNow.Contains(ip), cfg.Whitelist.Contains(ip), ip == myIp));
            if (!string.IsNullOrWhiteSpace(q)) rows = rows.Where(x => x.Ip.Contains(q.Trim(), StringComparison.OrdinalIgnoreCase));
            rows = rows.Where(x => !x.IsBlocked);              // IP đang bị chặn xem ở tab Chặn
            return Page(rows.OrderByDescending(x => x.Requests).ThenByDescending(x => x.Blocked), pageIndex, pageSize);
        }

        public async Task<Paginated<TrafficPathRow>> GetTopPathsAsync(string range, string? q, int pageIndex, int pageSize)
        {
            var rows = (await stats.GetTopAsync("path", 2000, Span(range), 1000)).Select(x => new TrafficPathRow(x.Key, x.Count));
            if (!string.IsNullOrWhiteSpace(q)) rows = rows.Where(x => x.Path.Contains(q.Trim(), StringComparison.OrdinalIgnoreCase));
            return Page(rows, pageIndex, pageSize);
        }

        public async Task<Paginated<BlockedIpRow>> GetBlockedAsync(string? q, int pageIndex, int pageSize)
        {
            var now = DateTime.UtcNow;
            var query = db.Set<BlockedIp>().AsNoTracking().Where(b => b.ExpiresAtUtc == null || b.ExpiresAtUtc > now);
            if (!string.IsNullOrWhiteSpace(q))
            {
                var like = $"%{q.Trim()}%";
                query = query.Where(b => EF.Functions.ILike(b.Ip, like) || (b.Reason != null && EF.Functions.ILike(b.Reason, like)));
            }

            pageSize = Math.Clamp(pageSize, 5, 200);
            var total = await query.CountAsync();
            var totalPages = Math.Max(1, (int)Math.Ceiling(total / (double)pageSize));
            pageIndex = Math.Clamp(pageIndex, 1, totalPages);
            var items = await query.OrderByDescending(b => b.CreatedAt).Skip((pageIndex - 1) * pageSize).Take(pageSize)
                .Select(b => new BlockedIpRow(b.GuidId, b.Ip, b.Reason, b.Source, b.ExpiresAtUtc, b.CreatedAt))
                .ToListAsync();
            return new Paginated<BlockedIpRow> { Items = items, TotalItems = total, PageIndex = pageIndex, PageSize = pageSize };
        }

        public async Task BlockAsync(string ip, string? reason, int? minutes, string? myIp)
        {
            ip = ip?.Trim() ?? "";
            if (!IPAddress.TryParse(ip, out var addr))
                throw CustomException.BadRequest("Địa chỉ IP không hợp lệ");
            ip = (addr.IsIPv4MappedToIPv6 ? addr.MapToIPv4() : addr).ToString();

            var cfg = await configs.GetAsync();
            if (cfg.Whitelist.Contains(ip))
                throw CustomException.BadRequest("IP này nằm trong danh sách trắng, không thể chặn");
            if (myIp == ip)
                throw CustomException.BadRequest("Không thể tự chặn IP đang dùng để truy cập");

            TimeSpan? duration = minutes is > 0 ? TimeSpan.FromMinutes(Math.Min(minutes.Value, 60 * 24 * 365)) : null;
            await blocks.BlockAsync(ip, reason, "Manual", duration);
        }

        public async Task UnblockAsync(Guid id)
        {
            if (!await blocks.UnblockAsync(id)) throw CustomException.NotFound("Không tìm thấy IP bị chặn");
        }

        public async Task<TrafficConfigDto> GetConfigAsync(string? myIp)
        {
            var cfg = await configs.GetAsync();
            return new TrafficConfigDto(myIp, cfg.Tracking, cfg.RatePerMin, cfg.AutoBlockMinutes,
                string.Join(", ", cfg.Whitelist.OrderBy(x => x)));
        }

        public async Task UpdateConfigAsync(TrafficConfigUpdate request)
        {
            if (request.RatePerMin is < 0 or > 1_000_000) throw CustomException.BadRequest("Số request tối đa mỗi phút phải từ 0 đến 1.000.000");
            if (request.AutoBlockMinutes is < 0 or > 60 * 24 * 30) throw CustomException.BadRequest("Thời gian tự khóa phải từ 0 đến 43.200 phút");

            var ips = (request.Whitelist ?? "")
                .Split([',', ';', ' ', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Distinct().ToList();
            foreach (var ip in ips)
                if (!IPAddress.TryParse(ip, out _)) throw CustomException.BadRequest($"'{ip}' không phải địa chỉ IP hợp lệ");

            await settings.UpdateValuesAsync(new Dictionary<string, string?>
            {
                [TrafficConfigKeys.TRACKING_ENABLED] = request.TrackingEnabled ? "true" : "false",
                [TrafficConfigKeys.RATE_LIMIT_PER_MIN] = request.RatePerMin.ToString(),
                [TrafficConfigKeys.AUTO_BLOCK_MINUTES] = request.AutoBlockMinutes.ToString(),
                [TrafficConfigKeys.IP_WHITELIST] = string.Join(",", ips)
            });
            configs.Invalidate();
        }
    }
}
