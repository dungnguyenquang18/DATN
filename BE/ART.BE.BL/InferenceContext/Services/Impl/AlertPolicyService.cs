using ART.BE.BL.Base;
using ART.BE.BL.InferenceContext.DTOs;
using ART.BE.BL.InferenceContext.Entities;
using ART.BE.BL.InferenceContext.Enums;
using ART.BE.BL.InferenceContext.Requests;
using ART.BE.BL.SystemContext.Entities;
using ART.BE.BL.SystemContext.Enums;
using ART.BE.Shared.Exceptions;
using Microsoft.Extensions.Logging;

namespace ART.BE.BL.InferenceContext.Services.Impl
{
    public class AlertPolicyService : BaseService, IAlertPolicyService
    {
        public const double DefaultThreshold = 0.5;

        /// <summary>Khóa trong bảng Settings lưu số mẫu log nguyên nhân; chưa có thì dùng INFERENCE_CAUSE_TOPK.</summary>
        public const string CauseTopNKey = "RCA_CAUSE_TOP_N";
        public const int DefaultCauseTopN = 5;
        public const int MaxCauseTopN = 20;

        private readonly IUnitOfWork _unitOfWork;

        public AlertPolicyService(ILoggerFactory loggerFactory, IUnitOfWork unitOfWork) : base(loggerFactory)
        {
            _unitOfWork = unitOfWork;
        }

        public async Task<AlertPolicyDto> GetAsync()
        {
            var policy = await GetOrCreateAsync();
            return ToDto(policy, await GetCauseTopNAsync());
        }

        public async Task<AlertPolicyDto> UpdateAsync(AlertPolicyUpdateRequest request)
        {
            if (request.Mode != AlertMode.Threshold)
                throw CustomException.BadRequest("Chính sách cảnh báo thiết bị chỉ hỗ trợ chế độ ngưỡng xác suất");
            if (request.Value is not (> 0 and <= 1))
                throw CustomException.BadRequest("Ngưỡng xác suất phải nằm trong khoảng (0, 1]");
            if (request.CauseTopN is < 1 or > MaxCauseTopN)
                throw CustomException.BadRequest($"Số nguyên nhân (Top N) phải là số nguyên từ 1 đến {MaxCauseTopN}");

            var policy = await GetOrCreateAsync();
            policy.Mode = request.Mode;
            policy.Value = request.Value;
            _unitOfWork.Repository<AlertPolicy>().Update(policy);
            if (request.CauseTopN is int topN) await SetCauseTopNAsync(topN);
            await _unitOfWork.SaveChangesAsync();
            _logger.LogInformation("Cập nhật chính sách cảnh báo: ngưỡng {Value}, Top N nguyên nhân {CauseTopN}", policy.Value, request.CauseTopN);
            return ToDto(policy, request.CauseTopN ?? await GetCauseTopNAsync());
        }

        /// <summary>
        /// Ngưỡng đang có hiệu lực. Bản ghi cũ còn ở chế độ TopN lưu số thiết bị chứ không phải xác suất nên dùng ngưỡng mặc định.
        /// </summary>
        public static double EffectiveThreshold(AlertPolicy? policy)
            => policy is { Mode: AlertMode.Threshold } ? policy.Value : DefaultThreshold;

        /// <summary>Đọc giá trị trong bảng Settings; thiếu hoặc ngoài khoảng cho phép thì dùng giá trị dự phòng.</summary>
        public static int ParseCauseTopN(string? value, int fallback)
            => int.TryParse(value, out var n) && n is >= 1 and <= MaxCauseTopN ? n : fallback;

        private async Task<int> GetCauseTopNAsync()
        {
            var value = await _unitOfWork.Repository<Setting>().GetFirstAsync(s => s.Key == CauseTopNKey, s => s.Value);
            var fallback = int.TryParse(Environment.GetEnvironmentVariable("INFERENCE_CAUSE_TOPK"), out var k) && k >= 0 ? k : DefaultCauseTopN;
            return ParseCauseTopN(value, fallback);
        }

        private async Task SetCauseTopNAsync(int topN)
        {
            var repo = _unitOfWork.Repository<Setting>();
            var row = await repo.GetFirstAsync(s => s.Key == CauseTopNKey);
            if (row == null)
            {
                repo.Add(new Setting
                {
                    Key = CauseTopNKey,
                    Group = "Chính sách cảnh báo",
                    ValueType = SettingFieldValueType.Int,
                    Description = $"Số mẫu log nguyên nhân tối đa cho mỗi thiết bị cảnh báo (1 đến {MaxCauseTopN})",
                    Value = topN.ToString(),
                    IsDefault = true
                });
                return;
            }
            row.Value = topN.ToString();
            repo.Update(row);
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

        private static AlertPolicyDto ToDto(AlertPolicy p, int causeTopN) => new()
        {
            Mode = nameof(AlertMode.Threshold),
            Value = EffectiveThreshold(p),
            CauseTopN = causeTopN,
            LastModifiedAt = p.LastModifiedAt,
            LastModifiedBy = p.LastModifiedBy
        };
    }
}
