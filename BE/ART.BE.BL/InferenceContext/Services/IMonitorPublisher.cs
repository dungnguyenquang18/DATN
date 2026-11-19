using ART.BE.BL.InferenceContext.DTOs;

namespace ART.BE.BL.InferenceContext.Services
{
    /// <summary>Phát sự kiện kết quả chu kỳ suy luận để dashboard NOC cập nhật realtime (qua Redis Pub/Sub → SignalR hub).</summary>
    public interface IMonitorPublisher
    {
        Task PublishRunAsync(InferenceRunResultDto result);
        Task PublishFailedAsync(DateTime? windowEndUtc, string error);
    }
}
