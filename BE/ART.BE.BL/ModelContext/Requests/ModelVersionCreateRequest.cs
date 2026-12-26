using ART.BE.BL.ModelContext.Entities;
using ART.BE.Shared.Attributes;
using ART.BE.Shared.Requests;
using Mapster;
using System.ComponentModel.DataAnnotations;

namespace ART.BE.BL.ModelContext.Requests
{
    public class ModelVersionCreateRequest : CreateRequest<ModelVersion>
    {
        [AppDisplayName("Tên phiên bản")]
        [AppRequired]
        [AppLength(max: 50, min: 1)]
        [Unique(typeof(ModelVersion), nameof(ModelVersion.Name))]
        public string? Name { get; set; }

        /// <summary>Tên mô hình trên AI server. Có trường này thì loại, tệp trọng số và mã băm được lấy từ AI server.</summary>
        [AppDisplayName("Mô hình trên AI server")]
        [AppLength(max: 100, min: 0)]
        public string? ModelKey { get; set; }

        /// <summary>Chỉ cần khi AI server chưa bật quản lý mô hình (không có ModelKey)</summary>
        [AppDisplayName("Đường dẫn trọng số")]
        [AppLength(max: 255, min: 0)]
        public string? ArtPath { get; set; }

        [AppDisplayName("Đường dẫn mô hình LightGBM")]
        [AppLength(max: 255, min: 0)]
        public string? LgbmPath { get; set; }

        [AppDisplayName("Trọng số kết hợp")]
        public double CombineWeight { get; set; } = 1;

        /// <summary>Phiên bản từ điển (LogDictionary.Version) mà mô hình này dùng</summary>
        [AppDisplayName("Phiên bản từ điển")]
        [AppRequired]
        [AdaptIgnore]
        public string? DictionaryVersion { get; set; }

        [AppDisplayName("Mô tả")]
        [AppLength(max: 1000, min: 0)]
        public string? Description { get; set; }

        [Range(0, 1, ErrorMessage = "Precision phải trong khoảng 0 đến 1")] public double? Precision { get; set; }
        [Range(0, 1, ErrorMessage = "Recall phải trong khoảng 0 đến 1")] public double? Recall { get; set; }
        [Range(0, 1, ErrorMessage = "F1 phải trong khoảng 0 đến 1")] public double? F1 { get; set; }
        [Range(0, 1, ErrorMessage = "AUC-ROC phải trong khoảng 0 đến 1")] public double? AucRoc { get; set; }
        [Range(0, 1, ErrorMessage = "Ngưỡng khuyến nghị phải trong khoảng 0 đến 1")] public double? RecommendedThreshold { get; set; }
    }

    /// <summary>Sửa thông tin mô tả. Mô hình và từ điển không đổi được: đăng ký bản mới để giữ truy vết dự báo cũ.</summary>
    public class ModelVersionUpdateRequest
    {
        [AppDisplayName("Tên phiên bản")]
        [AppRequired]
        [AppLength(max: 50, min: 1)]
        public string? Name { get; set; }

        [AppDisplayName("Mô tả")]
        [AppLength(max: 1000, min: 0)]
        public string? Description { get; set; }

        [Range(0, 1, ErrorMessage = "Precision phải trong khoảng 0 đến 1")] public double? Precision { get; set; }
        [Range(0, 1, ErrorMessage = "Recall phải trong khoảng 0 đến 1")] public double? Recall { get; set; }
        [Range(0, 1, ErrorMessage = "F1 phải trong khoảng 0 đến 1")] public double? F1 { get; set; }
        [Range(0, 1, ErrorMessage = "AUC-ROC phải trong khoảng 0 đến 1")] public double? AucRoc { get; set; }
        [Range(0, 1, ErrorMessage = "Ngưỡng khuyến nghị phải trong khoảng 0 đến 1")] public double? RecommendedThreshold { get; set; }
    }

    public class ModelArchiveRequest
    {
        public bool IsArchived { get; set; }
    }

    /// <summary>Nhập một phiên bản từ điển. Vị trí trong Templates chính là mã khái niệm.</summary>
    public class LogDictionaryCreateRequest
    {
        [AppDisplayName("Phiên bản từ điển")]
        [AppRequired]
        [AppLength(max: 30, min: 1)]
        public string? Version { get; set; }

        [AppDisplayName("Danh sách mẫu log")]
        [AppRequired]
        public List<string>? Templates { get; set; }
    }
}
