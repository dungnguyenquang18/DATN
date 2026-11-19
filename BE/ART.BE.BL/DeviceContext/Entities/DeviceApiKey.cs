using ART.BE.Shared.Base;

namespace ART.BE.BL.DeviceContext.Entities
{
    /// <summary>
    /// Khóa API để thiết bị gửi log qua HTTP. Chỉ lưu hash SHA-256 của khóa (khóa gốc chỉ hiện một lần khi tạo).
    /// Một thiết bị có thể có nhiều khóa để xoay vòng; khóa bị thu hồi hoặc hết hạn thì không dùng được.
    /// </summary>
    public class DeviceApiKey : BaseEntity
    {
        public long DeviceId { get; set; }
        public Device Device { get; set; } = null!;

        /// <summary>Tên gợi nhớ (ví dụ "simulator-1").</summary>
        public string Name { get; set; } = string.Empty;

        /// <summary>SHA-256 (hex) của khóa gốc.</summary>
        public string KeyHash { get; set; } = string.Empty;

        /// <summary>Vài ký tự đầu của khóa để nhận biết trong danh sách.</summary>
        public string Prefix { get; set; } = string.Empty;

        public DateTime? ExpiresAtUtc { get; set; }
        public DateTime? RevokedAtUtc { get; set; }
        public DateTime? LastUsedAtUtc { get; set; }
    }
}
