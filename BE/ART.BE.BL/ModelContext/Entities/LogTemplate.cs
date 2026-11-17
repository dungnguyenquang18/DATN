using ART.BE.Shared.Base;

namespace ART.BE.BL.ModelContext.Entities
{
    /// <summary>Mẫu log ứng với một mã khái niệm trong một phiên bản từ điển.</summary>
    public class LogTemplate : BaseEntity
    {
        public long DictionaryId { get; set; }
        public LogDictionary Dictionary { get; set; } = null!;

        public int ConceptId { get; set; }
        public string Content { get; set; } = string.Empty;
    }
}
