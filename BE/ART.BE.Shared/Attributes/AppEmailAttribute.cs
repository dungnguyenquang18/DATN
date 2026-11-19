using ART.BE.Shared.Utils;
using System.ComponentModel.DataAnnotations;
using System.Text.RegularExpressions;

namespace ART.BE.Shared.Attributes
{
    /// <summary>
    /// Validate trường email
    /// </summary>
    [AttributeUsage(AttributeTargets.Property, AllowMultiple = false)]
    public class AppEmailAttribute : ValidationAttribute
    {
        private static readonly Regex EmailRegex = new(@"^[^@\s]+@[^@\s]+\.[^@\s]+$", RegexOptions.Compiled | RegexOptions.IgnoreCase);

        protected override ValidationResult? IsValid(object? value, ValidationContext validationContext)
        {
            // Giá trị null được coi là hợp lệ, vì thuộc tính này có thể không bắt buộc.
            if (value == null)
            {
                return ValidationResult.Success;
            }

            if (value is not string str || !EmailRegex.IsMatch(str))
            {
                var displayName = ValidationUtil.GetDisplayName(validationContext.ObjectType, validationContext.MemberName ?? string.Empty);
                return new ValidationResult($"{displayName} không đúng định dạng email.");
            }

            return ValidationResult.Success;
        }
    }
}
