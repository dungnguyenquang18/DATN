using ART.BE.BL.Base;
using ART.BE.BL.DeviceContext.DTOs;
using ART.BE.BL.DeviceContext.Entities;

namespace ART.BE.BL.DeviceContext.Services
{
    public interface IDeviceService : ICRUDService<Device>
    {
        /// <summary>Bật/tắt giám sát một thiết bị</summary>
        Task<DeviceDto> SetMonitoredAsync(Guid id, bool isMonitored);
    }
}
