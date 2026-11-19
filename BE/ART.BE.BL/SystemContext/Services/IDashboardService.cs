using ART.BE.BL.SystemContext.DTOs;

namespace ART.BE.BL.SystemContext.Services
{
    /// <summary>Số liệu cho trang tổng quan quản trị</summary>
    public interface IDashboardService
    {
        /// <summary>Máy chủ đang chạy + ping các host cấu hình ở PING_TARGETS</summary>
        Task<SystemStatusDto> GetSystemAsync();
        /// <summary>range: 24h | 7d | 30d; tz = số phút lệch giờ của client</summary>
        Task<DashboardCountsDto> GetCountsAsync(string range, int tz);
        /// <summary>range: 24h | 7d | 30d | 12m</summary>
        Task<DashboardTrafficDto> GetTrafficAsync(string range, int tz);
    }
}
