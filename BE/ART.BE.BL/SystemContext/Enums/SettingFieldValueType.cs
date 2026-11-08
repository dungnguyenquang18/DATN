using System.ComponentModel;

namespace ART.BE.BL.SystemContext.Enums
{
    /// <summary>
    /// Kiểu giá trị của trường cấu hình
    /// </summary>
    public enum SettingFieldValueType
    {
        [Description("Chuỗi")]
        String,

        [Description("Số nguyên")]
        Int,

        [Description("True/False")]
        Bool,

        [Description("Ngày giờ")]
        DateTime,

        [Description("Số thực")]
        Decimal,

        [Description("Chọn mặc định 1")]
        SelectOne,

        [Description("Chọn mặc định nhiều")]
        SelectMany,

        [Description("File")]
        File,

        [Description("Chuỗi JSON")]
        Json,
    }
}
