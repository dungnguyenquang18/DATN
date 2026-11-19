using ART.BE.BL.ModelContext.Entities;
using ART.BE.Shared.Attributes;
using ART.BE.Shared.Requests;
using Mapster;

namespace ART.BE.BL.ModelContext.Requests
{
    public class ModelVersionCreateRequest : CreateRequest<ModelVersion>
    {
        [AppDisplayName("Tên phiên bản")]
        [AppRequired]
        [AppLength(max: 50, min: 1)]
        [Unique(typeof(ModelVersion), nameof(ModelVersion.Name))]
        public string? Name { get; set; }

        [AppDisplayName("Đường dẫn trọng số ART")]
        [AppRequired]
        [AppLength(max: 255, min: 1)]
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
    }
}
