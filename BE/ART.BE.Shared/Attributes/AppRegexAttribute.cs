using ART.BE.Shared.Utils;
using System.ComponentModel.DataAnnotations;
using System.Text.RegularExpressions;

namespace ART.BE.Shared.Attributes
{
    /// <summary>
    /// Validate chuỗi dựa trên biểu thức chính quy (Regex)
    /// </summary>
    [AttributeUsage(AttributeTargets.Property, AllowMultiple = false)]
    public class AppRegexAttribute : ValidationAttribute
    {
        public string Pattern { get; }
        private readonly Regex _regex;

        public AppRegexAttribute(string pattern, string? errorMessage = null)
        {
            Pattern = pattern ?? throw new ArgumentNullException(nameof(pattern));
            _regex = new Regex(pattern, RegexOptions.Compiled);
            if (!string.IsNullOrWhiteSpace(errorMessage))
            {
                ErrorMessage = errorMessage;
            }
        }

        protected override ValidationResult? IsValid(object? value, ValidationContext validationContext)
        {
            // Bỏ qua kiểm tra nếu giá trị null hoặc rỗng
            if (value == null || (value is string str && string.IsNullOrEmpty(str)))
            {
                return ValidationResult.Success;
            }

            if (value is not string inputStr || !_regex.IsMatch(inputStr))
            {
                var displayName = ValidationUtil.GetDisplayName(validationContext.ObjectType, validationContext.MemberName ?? string.Empty);

                var msg = !string.IsNullOrWhiteSpace(ErrorMessage)
                    ? (ErrorMessage.Contains("{0}") ? string.Format(ErrorMessage, displayName) : ErrorMessage)
                    : $"{displayName} không đúng định dạng.";

                return new ValidationResult(msg);
            }

            return ValidationResult.Success;
        }
    }
}
