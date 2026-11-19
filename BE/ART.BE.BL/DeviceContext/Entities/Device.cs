using ART.BE.Shared.Base;

namespace ART.BE.BL.DeviceContext.Entities
{
    /// <summary>Thiết bị mạng được giám sát. LastModifiedAt = thời điểm cập nhật trạng thái giám sát.</summary>
    public class Device : BaseEntity
    {
        /// <summary>Mã thiết bị ở hệ thống nguồn (device_id trong dataset).</summary>
        public int ExternalId { get; set; }
        public string Ip { get; set; } = string.Empty;
        public string Hostname { get; set; } = string.Empty;
        public bool IsMonitored { get; set; } = true;

        public ICollection<LogWindow> Windows { get; set; } = new List<LogWindow>();
    }
}
