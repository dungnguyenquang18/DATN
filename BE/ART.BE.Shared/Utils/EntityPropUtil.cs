using System.Collections.Concurrent;
using System.Reflection;

namespace ART.BE.Shared.Utils
{
    /// <summary>
    /// Lớp tiện ích để lưu trữ và truy xuất thông tin về các thuộc tính của thực thể (entity)
    /// </summary>
    public class EntityPropUtil
    {
        private static readonly ConcurrentDictionary<Type, PropertyInfo[]> _stringProps = new();

        public static PropertyInfo[] GetStringProperties(Type type)
        {
            return _stringProps.GetOrAdd(type, t =>
                t.GetProperties(BindingFlags.Public | BindingFlags.Instance)
                 .Where(p => p.PropertyType == typeof(string) && p.CanRead)
                 .ToArray());
        }
    }
}
