using ART.BE.BL.InferenceContext.DTOs;
using ART.BE.Shared.DTOs;

namespace ART.BE.BL.InferenceContext.Services
{
    /// <summary>Truy vấn kết quả dự báo cho API (chỉ đọc)</summary>
    public interface IPredictionQueryService
    {
        Task<RunDto?> GetLatestRunAsync();

        /// <summary>Cảnh báo của một chu kỳ (null = chu kỳ hoàn thành gần nhất), xác suất giảm dần</summary>
        Task<AlertListDto> GetAlertsAsync(Guid? runId);

        Task<PredictionDetailDto> GetPredictionAsync(Guid predictionId);

        Task<Paginated<DevicePredictionDto>> GetDevicePredictionsAsync(Guid deviceId, DateTime? fromUtc, DateTime? toUtc, int pageIndex, int pageSize);

        Task<List<RunQualityDto>> GetQualityAsync(DateTime? fromUtc, DateTime? toUtc);

        Task<List<DeviceQualityDto>> GetDeviceQualityAsync(Guid runId);
    }
}
