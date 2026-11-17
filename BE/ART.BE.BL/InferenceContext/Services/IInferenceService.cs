using ART.BE.BL.InferenceContext.DTOs;

namespace ART.BE.BL.InferenceContext.Services
{
    public interface IInferenceService
    {
        /// <summary>
        /// Chạy một chu kỳ suy luận. windowEndUtc = null: lấy cửa sổ log mới nhất đang có.
        /// Chạy lại cùng cửa sổ không tạo bản ghi trùng (chu kỳ đã Done thì bỏ qua).
        /// </summary>
        Task<InferenceRunResultDto> RunCycleAsync(DateTime? windowEndUtc, Action<string>? log, CancellationToken ct);
    }
}
