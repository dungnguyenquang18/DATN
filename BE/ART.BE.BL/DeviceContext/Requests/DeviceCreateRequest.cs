using ART.BE.BL.DeviceContext.Entities;
using ART.BE.Shared.Attributes;
using ART.BE.Shared.Requests;

namespace ART.BE.BL.DeviceContext.Requests
{
    public class DeviceCreateRequest : CreateRequest<Device>
    {
        [AppDisplayName("Mã thiết bị ở hệ thống nguồn")]
        public int ExternalId { get; set; }

        [AppDisplayName("Địa chỉ IP")]
        [AppRequired]
        [AppLength(max: 45, min: 3)]
        [Unique(typeof(Device), nameof(Device.Ip))]
        public string? Ip { get; set; }

        [AppDisplayName("Tên thiết bị")]
        [AppRequired]
        [AppLength(max: 100, min: 1)]
        public string? Hostname { get; set; }

        public bool IsMonitored { get; set; } = true;
    }
}
