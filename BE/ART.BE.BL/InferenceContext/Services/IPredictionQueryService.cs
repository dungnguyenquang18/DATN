using ART.BE.BL.InferenceContext.DTOs;
using ART.BE.Shared.DTOs;

namespace ART.BE.BL.InferenceContext.Services
{
    /// <summary>Truy vấn kết quả dự báo cho API (chỉ đọc)</summary>
    public interface IPredictionQueryService
    {
        Task<RunDto?> GetLatestRunAsync();

        /// <summary>Danh sách chu kỳ (mới nhất trước), lọc theo khoảng thời gian kết thúc cửa sổ và trạng thái</summary>
        Task<Paginated<RunDto>> GetRunsAsync(DateTime? fromUtc, DateTime? toUtc, string? status, int pageIndex, int pageSize);

        /// <summary>
        /// Dự báo của một chu kỳ (null = chu kỳ hoàn thành gần nhất), xác suất giảm dần.
        /// onlyAlerts = true chỉ lấy thiết bị bị cảnh báo; search lọc theo hostname hoặc IP.
        /// </summary>
        Task<AlertListDto> GetAlertsAsync(Guid? runId, bool onlyAlerts = true, string? search = null);

        /// <summary>Log gần đây của một thiết bị (đọc từ MongoDB), mới nhất trước. Mặc định 15 phút gần nhất, tối đa 1000 dòng</summary>
        Task<List<DeviceLogDto>> GetDeviceLogsAsync(Guid deviceId, DateTime? fromUtc, DateTime? toUtc, int limit);

        /// <summary>Tóm tắt một thiết bị: thông tin, dự báo gần nhất, số cảnh báo 24 giờ qua, chất lượng dữ liệu gần nhất</summary>
        Task<DeviceSummaryDto> GetDeviceSummaryAsync(Guid deviceId);

        Task<PredictionDetailDto> GetPredictionAsync(Guid predictionId);

        Task<Paginated<DevicePredictionDto>> GetDevicePredictionsAsync(Guid deviceId, DateTime? fromUtc, DateTime? toUtc, int pageIndex, int pageSize);

        Task<List<RunQualityDto>> GetQualityAsync(DateTime? fromUtc, DateTime? toUtc);

        Task<List<DeviceQualityDto>> GetDeviceQualityAsync(Guid runId);
    }
}
