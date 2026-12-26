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

        /// <summary>Khóa trong bảng Settings lưu số thiết bị tối đa được cảnh báo mỗi chu kỳ.</summary>
        public const string TopNKey = "ALERT_TOP_N";
        public const int DefaultTopN = 10;

        private readonly IUnitOfWork _unitOfWork;

        public AlertPolicyService(ILoggerFactory loggerFactory, IUnitOfWork unitOfWork) : base(loggerFactory)
        {
            _unitOfWork = unitOfWork;
        }

        public async Task<AlertPolicyDto> GetAsync()
        {
            var policy = await GetOrCreateAsync();
            return ToDto(policy, await GetTopNAsync());
        }

        public async Task<AlertPolicyDto> UpdateAsync(AlertPolicyUpdateRequest request)
        {
            if (request.Mode != AlertMode.Threshold)
                throw CustomException.BadRequest("Chính sách cảnh báo thiết bị chỉ hỗ trợ chế độ ngưỡng xác suất");
            if (request.Value is not (> 0 and <= 1))
                throw CustomException.BadRequest("Ngưỡng xác suất phải nằm trong khoảng (0, 1]");
            if (request.TopN is < 1)
                throw CustomException.BadRequest("Số thiết bị cảnh báo (Top N) phải là số nguyên từ 1 trở lên");

            var policy = await GetOrCreateAsync();
            policy.Mode = request.Mode;
            policy.Value = request.Value;
            _unitOfWork.Repository<AlertPolicy>().Update(policy);
            if (request.TopN is int topN) await SetTopNAsync(topN);
            await _unitOfWork.SaveChangesAsync();
            _logger.LogInformation("Cập nhật chính sách cảnh báo: ngưỡng {Value}, Top N {TopN}", policy.Value, request.TopN);
            return ToDto(policy, request.TopN ?? await GetTopNAsync());
        }

        /// <summary>
        /// Ngưỡng đang có hiệu lực. Bản ghi cũ còn ở chế độ TopN lưu số thiết bị chứ không phải xác suất nên dùng ngưỡng mặc định.
        /// </summary>
        public static double EffectiveThreshold(AlertPolicy? policy)
            => policy is { Mode: AlertMode.Threshold } ? policy.Value : DefaultThreshold;

        /// <summary>Đọc Top N trong bảng Settings; thiếu hoặc không hợp lệ thì dùng giá trị mặc định.</summary>
        public static int ParseTopN(string? value)
            => int.TryParse(value, out var n) && n >= 1 ? n : DefaultTopN;

        private async Task<int> GetTopNAsync()
        {
            var value = await _unitOfWork.Repository<Setting>().GetFirstAsync(s => s.Key == TopNKey, s => s.Value);
            return ParseTopN(value);
        }

        private async Task SetTopNAsync(int topN)
        {
            var repo = _unitOfWork.Repository<Setting>();
            var row = await repo.GetFirstAsync(s => s.Key == TopNKey);
            if (row == null)
            {
                repo.Add(new Setting
                {
                    Key = TopNKey,
                    Group = "Chính sách cảnh báo",
                    ValueType = SettingFieldValueType.Int,
                    Description = "Số thiết bị tối đa được cảnh báo mỗi chu kỳ (từ 1 trở lên)",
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

        private static AlertPolicyDto ToDto(AlertPolicy p, int topN) => new()
        {
            Mode = nameof(AlertMode.Threshold),
            Value = EffectiveThreshold(p),
            TopN = topN,
            LastModifiedAt = p.LastModifiedAt,
            LastModifiedBy = p.LastModifiedBy
        };
    }
}
