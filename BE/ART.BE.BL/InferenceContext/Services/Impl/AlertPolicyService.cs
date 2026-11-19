using ART.BE.BL.Base;
using ART.BE.BL.InferenceContext.DTOs;
using ART.BE.BL.InferenceContext.Entities;
using ART.BE.BL.InferenceContext.Enums;
using ART.BE.BL.InferenceContext.Requests;
using ART.BE.Shared.Exceptions;
using Microsoft.Extensions.Logging;

namespace ART.BE.BL.InferenceContext.Services.Impl
{
    public class AlertPolicyService : BaseService, IAlertPolicyService
    {
        public const double DefaultThreshold = 0.5;
        private readonly IUnitOfWork _unitOfWork;

        public AlertPolicyService(ILoggerFactory loggerFactory, IUnitOfWork unitOfWork) : base(loggerFactory)
        {
            _unitOfWork = unitOfWork;
        }

        public async Task<AlertPolicyDto> GetAsync()
        {
            var policy = await GetOrCreateAsync();
            return ToDto(policy);
        }

        public async Task<AlertPolicyDto> UpdateAsync(AlertPolicyUpdateRequest request)
        {
            switch (request.Mode)
            {
                case AlertMode.Threshold:
                    if (request.Value is <= 0 or > 1)
                        throw CustomException.BadRequest("Ngưỡng xác suất phải nằm trong khoảng (0, 1]");
                    break;
                case AlertMode.TopN:
                    if (request.Value < 1 || request.Value != Math.Floor(request.Value))
                        throw CustomException.BadRequest("N phải là số nguyên từ 1 trở lên");
                    break;
                default:
                    throw CustomException.BadRequest("Chế độ cảnh báo không hợp lệ");
            }

            var policy = await GetOrCreateAsync();
            policy.Mode = request.Mode;
            policy.Value = request.Value;
            _unitOfWork.Repository<AlertPolicy>().Update(policy);
            await _unitOfWork.SaveChangesAsync();
            _logger.LogInformation("Cập nhật chính sách cảnh báo: {Mode} = {Value}", policy.Mode, policy.Value);
            return ToDto(policy);
        }

        private async Task<AlertPolicy> GetOrCreateAsync()
        {
            var repo = _unitOfWork.Repository<AlertPolicy>();
            var policy = (await repo.GetAllAsync(p => true, 1, 1, p => p.Id, true)).FirstOrDefault();
            if (policy != null) return policy;

            policy = new AlertPolicy { Mode = AlertMode.Threshold, Value = DefaultThreshold };
            repo.Add(policy);
            await _unitOfWork.SaveChangesAsync();
            return policy;
        }

        private static AlertPolicyDto ToDto(AlertPolicy p) => new()
        {
            Mode = p.Mode.ToString(),
            Value = p.Value,
            LastModifiedAt = p.LastModifiedAt,
            LastModifiedBy = p.LastModifiedBy
        };
    }
}
