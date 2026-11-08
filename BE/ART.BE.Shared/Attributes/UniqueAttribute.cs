using ART.BE.Shared.Utils;
using System.ComponentModel.DataAnnotations;
using System.Linq.Expressions;

namespace ART.BE.Shared.Attributes
{
    /// <summary>
    /// Check trùng dữ liệu trong Database. Sử dụng với các thuộc tính của Entity.
    /// </summary>
    [AttributeUsage(AttributeTargets.Property, AllowMultiple = false)]
    public class UniqueAttribute : ValidationAttribute
    {
        public Type EntityType { get; }
        public string? PropertyName { get; }

        public UniqueAttribute(Type entityType, string? propertyName = null)
        {
            EntityType = entityType;
            PropertyName = propertyName;
        }

        protected override ValidationResult? IsValid(object? value, ValidationContext validationContext)
        {
            // Bỏ qua kiểm tra nếu giá trị rỗng
            if (value == null || value is string s && string.IsNullOrWhiteSpace(s))
            {
                return ValidationResult.Success;
            }

            // Lấy service IUnitOfWork từ DI container của HTTP Request
            var uowType = Type.GetType("ART.BE.BL.Base.IUnitOfWork, ART.BE.BL");
            if (uowType == null) return ValidationResult.Success;

            var unitOfWork = validationContext.GetService(uowType);
            if (unitOfWork == null) return ValidationResult.Success;

            var targetPropName = PropertyName ?? validationContext.MemberName;
            if (string.IsNullOrEmpty(targetPropName))
            {
                return ValidationResult.Success;
            }

            var displayName = ValidationUtil.GetDisplayName(validationContext.ObjectType, validationContext.MemberName ?? string.Empty);

            // Lấy Repository tương ứng với EntityType từ UnitOfWork bằng Reflection
            var repoMethod = uowType.GetMethod("Repository")?.MakeGenericMethod(EntityType);
            if (repoMethod == null) return ValidationResult.Success;

            var repository = repoMethod.Invoke(unitOfWork, null);
            if (repository == null) return ValidationResult.Success;

            // Tạo LINQ Expression check trùng: e => e.PropertyName == value
            var param = Expression.Parameter(EntityType, "e");
            var prop = Expression.PropertyOrField(param, targetPropName);

            var targetType = Nullable.GetUnderlyingType(prop.Type) ?? prop.Type;
            object? convertedValue = value;
            if (value != null && value.GetType() != targetType)
            {
                if (targetType == typeof(Guid) && value is string strGuid && Guid.TryParse(strGuid, out var parsedGuid))
                {
                    convertedValue = parsedGuid;
                }
                else if (targetType.IsEnum)
                {
                    convertedValue = Enum.Parse(targetType, value.ToString()!);
                }
                else
                {
                    convertedValue = Convert.ChangeType(value, targetType);
                }
            }

            Expression valConst = Expression.Constant(convertedValue, targetType);
            if (valConst.Type != prop.Type)
            {
                valConst = Expression.Convert(valConst, prop.Type);
            }

            Expression body = Expression.Equal(prop, valConst);

            // Khi Update: Thêm điều kiện e.Id != request.Id để loại trừ chính bản ghi đang sửa
            var idProp = validationContext.ObjectType.GetProperty("Id");
            if (idProp != null)
            {
                var currentIdVal = idProp.GetValue(validationContext.ObjectInstance);
                if (currentIdVal is Guid currentId && currentId != Guid.Empty)
                {
                    var entityIdProp = Expression.PropertyOrField(param, "Id");
                    var currentIdConst = Expression.Constant(currentId, typeof(Guid));
                    var notEqualId = Expression.NotEqual(entityIdProp, currentIdConst);
                    body = Expression.AndAlso(body, notEqualId);
                }
            }

            var lambda = Expression.Lambda(body, param);

            // Gọi hàm ExistsAsync trên Repository để kiểm tra trong Database
            var existsMethod = repository.GetType().GetMethod("ExistsAsync");
            if (existsMethod == null) return ValidationResult.Success;

            var task = (Task<bool>)existsMethod.Invoke(repository, new object[] { lambda })!;
            var exists = task.GetAwaiter().GetResult();

            if (exists)
            {
                return new ValidationResult($"{displayName} đã tồn tại trong hệ thống.");
            }

            return ValidationResult.Success;
        }
    }
}
