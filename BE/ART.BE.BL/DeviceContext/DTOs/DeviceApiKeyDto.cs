namespace ART.BE.BL.DeviceContext.DTOs
{
    public class DeviceApiKeyDto
    {
        public Guid Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Prefix { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; }
        public DateTime? ExpiresAtUtc { get; set; }
        public DateTime? RevokedAtUtc { get; set; }
        public DateTime? LastUsedAtUtc { get; set; }
        public bool IsActive { get; set; }
    }

    /// <summary>Kết quả tạo khóa: <see cref="Key"/> là khóa gốc, chỉ trả về đúng một lần.</summary>
    public class DeviceApiKeyCreatedDto : DeviceApiKeyDto
    {
        public string Key { get; set; } = string.Empty;
    }

    public class DeviceApiKeyCreateRequest
    {
        public string? Name { get; set; }
        /// <summary>Số ngày hiệu lực; bỏ trống = không hết hạn.</summary>
        public int? ExpiresInDays { get; set; }
    }

    /// <summary>Thiết bị đã xác thực bằng khóa API.</summary>
    public record AuthenticatedDevice(long DeviceId, Guid DeviceGuid, string Ip, bool IsMonitored);
}
