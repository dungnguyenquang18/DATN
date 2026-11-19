using ART.BE.BL.InferenceContext.DTOs;
using ART.BE.BL.InferenceContext.Requests;

namespace ART.BE.BL.InferenceContext.Services
{
    public interface IAlertPolicyService
    {
        /// <summary>Chính sách hiện hành; chưa có thì tạo mặc định (Threshold 0.5)</summary>
        Task<AlertPolicyDto> GetAsync();
        Task<AlertPolicyDto> UpdateAsync(AlertPolicyUpdateRequest request);
    }
}
