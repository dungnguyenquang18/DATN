namespace ART.BE.BL.DeviceContext.DTOs
{
    public class DeviceDto
    {
        public Guid Id { get; set; }
        public int ExternalId { get; set; }
        public string Ip { get; set; } = string.Empty;
        public string Hostname { get; set; } = string.Empty;
        public bool IsMonitored { get; set; }
        public DateTime LastModifiedAt { get; set; }
    }
}
