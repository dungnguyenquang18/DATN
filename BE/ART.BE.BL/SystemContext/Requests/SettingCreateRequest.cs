using ART.BE.BL.SystemContext.DTOs;
using ART.BE.BL.SystemContext.Entities;
using ART.BE.BL.SystemContext.Enums;
using ART.BE.Shared.Attributes;
using ART.BE.Shared.Requests;
using System.Text.Json.Serialization;

namespace ART.BE.BL.SystemContext.Requests
{
    /// <summary>
    /// Request để lưu/cập nhật thiết lập hệ thống
    /// </summary>
    public class SettingCreateRequest : CreateRequest<Setting>
    {
        [AppDisplayName("Key cấu hình")]
        [AppRequired]
        [Unique(typeof(Setting), nameof(Setting.Key))]
        [AppRegex(@"^[A-Z0-9_]+$", "KEY cấu hình chỉ bao gồm chữ số, chữ cái in hoa và dấu gạch dưới _")]
        public string? Key { get; set; }

        [AppDisplayName("Tên nhóm cấu hình")]
        [AppRequired]
        public string? Group { get; set; }

        [AppDisplayName("Kiểu giá trị")]
        [AppRequired]
        [JsonConverter(typeof(JsonStringEnumConverter))]
        public SettingFieldValueType? ValueType { get; set; }

        [AppDisplayName("Giá trị")]
        [AppRequired]
        public string? Value { get; set; }

        [AppDisplayName("Mô tả cấu hình")]
        [AppRequired]
        public string? Description { get; set; }

        [AppDisplayName("Dữ liệu thêm")]
        public string? Extra { get; set; }
    }
}
