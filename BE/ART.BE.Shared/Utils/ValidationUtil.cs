using ART.BE.Shared.Attributes;
using System.ComponentModel;
using System.Reflection;

namespace ART.BE.Shared.Utils
{
    /// <summary>
    /// Các tiện ích liên quan đến việc xác thực dữ liệu
    /// </summary>
    public static class ValidationUtil
    {
        public static string GetDisplayName(PropertyInfo? property)
        {
            if (property == null) return "Trường dữ liệu";

            var appAttr = property.GetCustomAttribute<AppDisplayNameAttribute>();
            if (appAttr != null && !string.IsNullOrWhiteSpace(appAttr.Name))
            {
                return appAttr.Name;
            }

            var displayAttr = property.GetCustomAttribute<DisplayNameAttribute>();
            if (displayAttr != null && !string.IsNullOrWhiteSpace(displayAttr.DisplayName))
            {
                return displayAttr.DisplayName;
            }

            return property.Name;
        }

        public static string GetDisplayName(Type containerType, string propertyName)
        {
            var prop = containerType.GetProperty(propertyName);
            return GetDisplayName(prop);
        }
    }
}
