using ART.BE.Shared.Base;

namespace ART.BE.BL.DeviceContext.Entities
{
    /// <summary>Cửa sổ log 15 phút của một thiết bị, đã gán mã khái niệm. Là đầu vào của job suy luận. Thời gian lưu UTC.</summary>
    public class LogWindow : BaseEntity
    {
        public long DeviceId { get; set; }
        public Device Device { get; set; } = null!;

        public DateTime WindowStartUtc { get; set; }
        public DateTime WindowEndUtc { get; set; }

        /// <summary>Chuỗi mã khái niệm theo thứ tự thời gian (cột integer[]).</summary>
        public int[] Tokens { get; set; } = Array.Empty<int>();
        public int TokenCount { get; set; }

        /// <summary>Nhãn sự cố (chỉ có ở dữ liệu lịch sử, null ở dữ liệu mới).</summary>
        public bool? Label { get; set; }
    }
}
