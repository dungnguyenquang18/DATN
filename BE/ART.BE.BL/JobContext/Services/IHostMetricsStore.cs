using ART.BE.BL.JobContext.DTOs;

namespace ART.BE.BL.JobContext.Services
{
    /// <summary>Thông số máy của các host runner. Runner ghi (có hạn 30 giây), App đọc để hiển thị.</summary>
    public interface IHostMetricsStore
    {
        Task PublishAsync(string host, HostMetricsDto metrics);

        /// <summary>Host (theo tên) còn nhịp tim gần đây -> thông số</summary>
        Task<Dictionary<string, HostMetricsDto>> GetAllAsync();
    }
}
