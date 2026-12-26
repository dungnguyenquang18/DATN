using ART.BE.BL.InferenceContext.Entities;
using ART.BE.Shared.Base;

namespace ART.BE.BL.ModelContext.Entities
{
    /// <summary>Phiên bản mô hình dự báo, gắn với một phiên bản từ điển. Chỉ một bản IsActive tại một thời điểm.</summary>
    public class ModelVersion : BaseEntity
    {
        public string Name { get; set; } = string.Empty;

        /// <summary>Tên thư mục mô hình trên AI server (trong MODELS_DIR). Null = bản ghi kiểu cũ, chỉ khai báo đường dẫn.</summary>
        public string? ModelKey { get; set; }

        /// <summary>Loại mô hình AI server báo: art, logreg...</summary>
        public string? ModelType { get; set; }

        /// <summary>Mã băm SHA-256 của tệp trọng số lúc đăng ký; tệp bị thay sau đó sẽ bị phát hiện.</summary>
        public string? Sha256 { get; set; }

        public string ArtPath { get; set; } = string.Empty;
        public string? LgbmPath { get; set; }

        /// <summary>Trọng số kết hợp β giữa ART và LightGBM.</summary>
        public double CombineWeight { get; set; }

        public long DictionaryId { get; set; }
        public LogDictionary Dictionary { get; set; } = null!;

        public string? Description { get; set; }
        public double? Precision { get; set; }
        public double? Recall { get; set; }
        public double? F1 { get; set; }
        public double? AucRoc { get; set; }

        /// <summary>Ngưỡng cảnh báo khuyến nghị cho mô hình này (chỉ gợi ý, không tự đổi chính sách cảnh báo)</summary>
        public double? RecommendedThreshold { get; set; }

        public bool IsActive { get; set; }

        /// <summary>Đã lưu trữ: ẩn khỏi danh sách chọn, không kích hoạt được, vẫn giữ để truy vết dự báo cũ</summary>
        public bool IsArchived { get; set; }

        public ICollection<InferenceRun> Runs { get; set; } = new List<InferenceRun>();
    }
}
