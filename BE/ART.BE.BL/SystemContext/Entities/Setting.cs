using ART.BE.BL.SystemContext.Enums;
using ART.BE.Shared.Base;

namespace ART.BE.BL.SystemContext.Entities
{
    /// <summary>
    /// Thực thể đại diện cho một nhóm cấu hình hệ thống. Mỗi nhóm cấu hình có một loại xác định bởi SystemSettingType và chứa các giá trị cấu hình được lưu trữ dưới dạng JSON trong trường ConfigJsons. Trường Desc cung cấp mô tả cho cấu hình.
    /// </summary>
    public class Setting : BaseEntity
    {
        /// <summary>
        /// Key duy nhất để xác định cấu hình trong hệ thống.
        /// </summary>
        public string Key { get; set; }

        /// <summary>
        /// Nhóm cấu hình mà cấu hình này thuộc về
        /// </summary>
        public string Group { get; set; }

        /// <summary>
        /// Kiểu giá trị trường
        /// </summary>
        public SettingFieldValueType ValueType { get; set; }

        /// <summary>
        /// .Giá trị lưu dạng string, có thể là JSON hoặc các định dạng khác tùy thuộc vào ValueType.
        /// </summary>
        public string Value { get; set; }

        /// <summary>
        /// Mô tả cho cấu hình
        /// </summary>
        public string Description { get; set; }

        /// <summary>
        /// Thông tin bổ sung cho cấu hình, có thể là JSON hoặc các định dạng khác tùy thuộc vào ValueType.
        /// </summary>
        public string? Extra { get; set; }

        /// <summary>
        /// Cấu hình mặc định => Không thể xóa
        /// </summary>
        public bool IsDefault { get; set; } = false;
    }
}
