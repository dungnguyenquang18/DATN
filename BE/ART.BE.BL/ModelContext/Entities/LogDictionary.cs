using ART.BE.Shared.Base;

namespace ART.BE.BL.ModelContext.Entities
{
    /// <summary>Một phiên bản từ điển mẫu log (đóng băng sau khi tạo). Đặt tên LogDictionary để không trùng System.Collections.Generic.Dictionary.</summary>
    public class LogDictionary : BaseEntity
    {
        public string Version { get; set; } = string.Empty;
        public int ConceptCount { get; set; }

        public ICollection<LogTemplate> Templates { get; set; } = new List<LogTemplate>();
    }
}
