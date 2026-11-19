using System.ComponentModel;
using System.Reflection;

namespace ART.BE.Shared.Utils
{
    public static class EnumExtensions
    {
        public static string? GetDescription(this Enum value)
        {
            return value.GetType()
                .GetField(value.ToString())?
                .GetCustomAttribute<DescriptionAttribute>()?
                .Description;
        }
    }
}
