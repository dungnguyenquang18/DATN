using ART.BE.BL.DeviceContext.DTOs;

namespace ART.BE.BL.DeviceContext.Services
{
    public interface IDeviceApiKeyService
    {
        Task<DeviceApiKeyCreatedDto> CreateAsync(Guid deviceId, DeviceApiKeyCreateRequest request, string? createdBy);
        Task<List<DeviceApiKeyDto>> ListAsync(Guid deviceId);
        Task RevokeAsync(Guid deviceId, Guid keyId);

        /// <summary>Xác thực khóa gốc từ header. Null nếu sai, bị thu hồi hoặc hết hạn. Cập nhật LastUsedAtUtc (tối đa 1 lần/phút).</summary>
        Task<AuthenticatedDevice?> AuthenticateAsync(string? key);
    }
}
