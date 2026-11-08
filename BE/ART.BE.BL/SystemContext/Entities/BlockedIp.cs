using ART.BE.Shared.Base;

namespace ART.BE.BL.SystemContext.Entities
{
    /// <summary>IP bị chặn truy cập (thủ công hoặc tự động khi vượt giới hạn request). ExpiresAtUtc = null: chặn vĩnh viễn.</summary>
    public class BlockedIp : BaseEntity
    {
        public string Ip { get; set; } = string.Empty;
        public string? Reason { get; set; }

        /// <summary>"Manual" hoặc "Auto"</summary>
        public string Source { get; set; } = "Manual";

        public DateTime? ExpiresAtUtc { get; set; }
    }
}
