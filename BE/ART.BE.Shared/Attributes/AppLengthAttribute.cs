using ART.BE.Shared.Exceptions;
using ART.BE.Shared.Utils;
using System.ComponentModel.DataAnnotations;

namespace ART.BE.Shared.Attributes
{
    /// <summary>
    /// Validate độ dài chuỗi
    /// </summary>
    [AttributeUsage(AttributeTargets.Property, AllowMultiple = false)]
    public class AppLengthAttribute : ValidationAttribute
    {
        public int? Min { get; } = null;
        public int? Max { get; } = null;

        public AppLengthAttribute(int min, int max)
        {
            Min = min;
            Max = max;
        }

        protected override ValidationResult? IsValid(object? value, ValidationContext validationContext)
        {
            // Nếu giá trị là null, không cần kiểm tra độ dài
            if (value == null) return ValidationResult.Success;

            var displayName = ValidationUtil.GetDisplayName(validationContext.ObjectType, validationContext.MemberName ?? string.Empty);

            // Kiểm tra cấu hình Min và Max
            if (
                Min is null && Max is null ||
                Min.HasValue && Min < 0 || 
                Max.HasValue && Max <= 0 || 
                value is not string strValue)
            {
                throw CustomException.ServerError(devMsg: $"AppLengthAttribute không hợp lệ");
            }

            var length = strValue.Length;

            if (Min.HasValue && !Max.HasValue && length < Min.Value)
            {
                return new ValidationResult($"{displayName} phải có độ dài tối thiểu {Min} ký tự.");
            }
            
            if (!Min.HasValue && Max.HasValue && length > Max.Value)
            {
                return new ValidationResult($"{displayName} không được vượt quá {Max} ký tự.");
            }

            if (length < Min || length > Max)
            {
                return new ValidationResult($"{displayName} phải có độ dài từ {Min} đến {Max} ký tự.");
            }

            return ValidationResult.Success;
        }
    }
}
