using System.Collections;
using System.ComponentModel.DataAnnotations;
using ART.BE.Shared.Utils;

namespace ART.BE.Shared.Attributes
{
    /// <summary>
    /// Validate null
    /// </summary>
    [AttributeUsage(AttributeTargets.Property, AllowMultiple = false)]
    public class AppRequiredAttribute : ValidationAttribute
    {
        public bool AllowEmptyStrings { get; set; } = false;
        public bool AllowEmptyGuid { get; set; } = false;
        public bool AllowEmptyCollections { get; set; } = false;

        protected override ValidationResult? IsValid(object? value, ValidationContext validationContext)
        {
            var displayName = ValidationUtil.GetDisplayName(validationContext.ObjectType, validationContext.MemberName ?? string.Empty);

            if (value == null)
            {
                return new ValidationResult($"{displayName} không được để trống.");
            }

            if (!AllowEmptyStrings && value is string str && string.IsNullOrWhiteSpace(str))
            {
                return new ValidationResult($"{displayName} không được để trống.");
            }

            if (!AllowEmptyGuid && value is Guid guid && guid == Guid.Empty)
            {
                return new ValidationResult($"{displayName} không được để trống.");
            }

            if (!AllowEmptyCollections && value is IEnumerable enumerable && !enumerable.GetEnumerator().MoveNext())
            {
                return new ValidationResult($"{displayName} không được để trống.");
            }

            return ValidationResult.Success;
        }
    }
}
