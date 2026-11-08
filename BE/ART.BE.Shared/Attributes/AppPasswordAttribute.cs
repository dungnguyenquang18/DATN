using ART.BE.Shared.Utils;
using System.ComponentModel.DataAnnotations;

namespace ART.BE.Shared.Attributes
{
    /// <summary>
    /// Validate mật khẩu
    /// </summary>
    [AttributeUsage(AttributeTargets.Property, AllowMultiple = false)]
    public class AppPasswordAttribute : ValidationAttribute
    {
        public bool HasDigit { get; set; } = true;
        public bool HasUpper { get; set; } = true;
        public bool HasLower { get; set; } = true;
        public bool HasSpecial { get; set; } = true;
        public string SpecialCharacters { get; set; } = "@#$.!?&";
        public int MinLength { get; set; } = 6;
        public int MaxLength { get; set; } = 12;

        protected override ValidationResult? IsValid(object? value, ValidationContext validationContext)
        {
            var displayName = ValidationUtil.GetDisplayName(validationContext.ObjectType, validationContext.MemberName ?? "Mật khẩu");
            var errorMessage = ErrorMessage ?? 
                $"{displayName} hợp lệ dài từ {MinLength} đến {MaxLength} kí tự {(HasLower? ", in thường":"")}{(HasUpper ? ", in hoa" : "")}{(HasDigit ? ", chữ số" : "")}{(HasSpecial ? ", kí tự đặc biệt(" + SpecialCharacters + ")" : "")}";

            // Không kiểm tra null, để cho phép optional password
            if (value == null)
            {
                return ValidationResult.Success;
            }

            if (value is string str)
            {
                bool isValid = true;
                if (HasDigit)
                {
                    isValid &= str.Any(char.IsDigit);
                }

                if (HasUpper)
                {
                    isValid &= str.Any(char.IsUpper);
                }

                if (HasLower)
                {
                    isValid &= str.Any(char.IsLower);
                }

                if (HasSpecial)
                {
                    isValid &= str.Any(c => SpecialCharacters.Contains(c));
                }

                isValid &= str.Length >= MinLength && str.Length <= MaxLength;

                if (isValid)
                {
                    return ValidationResult.Success;
                }
            }

            return new ValidationResult(errorMessage);
        }
    }
}
