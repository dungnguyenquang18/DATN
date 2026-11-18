using ART.BE.App.Base;
using ART.BE.BL.DeviceContext.DTOs;
using ART.BE.BL.DeviceContext.Services;
using Microsoft.AspNetCore.Mvc;

namespace ART.BE.App.Controllers.Api
{
    /// <summary>Quản lý khóa API của thiết bị (dùng để gửi log qua /api/ingest/logs).</summary>
    [Route("api/devices/{deviceId:guid}/keys")]
    [ApiController]
    public class DeviceKeysController(ILoggerFactory loggerFactory, IDeviceApiKeyService keys) : BaseApiController(loggerFactory)
    {
        [HttpGet]
        public async Task<IActionResult> GetAll(Guid deviceId) => Ok(await keys.ListAsync(deviceId));

        /// <summary>Tạo khóa mới. Khóa gốc (trường key) chỉ trả về một lần duy nhất.</summary>
        [HttpPost]
        public async Task<IActionResult> Create(Guid deviceId, [FromBody] DeviceApiKeyCreateRequest request)
            => Ok(await keys.CreateAsync(deviceId, request ?? new DeviceApiKeyCreateRequest(), User.Identity?.Name));

        [HttpDelete("{keyId:guid}")]
        public async Task<IActionResult> Revoke(Guid deviceId, Guid keyId)
        {
            await keys.RevokeAsync(deviceId, keyId);
            return NoContent();
        }
    }
}
