using ART.BE.BL.SystemContext.DTOs;
using ART.BE.Shared.DTOs;

namespace ART.BE.BL.SystemContext.Services
{
    /// <summary>Quản lý lưu lượng truy cập: thống kê theo IP/đường dẫn, danh sách chặn IP, cấu hình</summary>
    public interface ITrafficAdminService
    {
        /// <summary>range: 24h | 7d | 30d. Không gồm IP đang bị chặn</summary>
        Task<Paginated<TrafficIpRow>> GetTopIpsAsync(string range, string? q, int pageIndex, int pageSize, string? myIp);
        Task<Paginated<TrafficPathRow>> GetTopPathsAsync(string range, string? q, int pageIndex, int pageSize);
        Task<Paginated<BlockedIpRow>> GetBlockedAsync(string? q, int pageIndex, int pageSize);
        /// <summary>minutes null hoặc 0 = vĩnh viễn; myIp là IP của người đang thao tác (không cho tự chặn)</summary>
        Task BlockAsync(string ip, string? reason, int? minutes, string? myIp);
        Task UnblockAsync(Guid id);
        Task<TrafficConfigDto> GetConfigAsync(string? myIp);
        Task UpdateConfigAsync(TrafficConfigUpdate request);
    }
}
