namespace ART.BE.Shared.Attributes
{
    /// <summary>
    /// Hiển thị tên hiển thị cho property trong thông báo lỗi validation request
    /// </summary>
    [AttributeUsage(AttributeTargets.Property, AllowMultiple = false)]
    public class AppDisplayNameAttribute : Attribute
    {
        public string Name { get; set; }

        public AppDisplayNameAttribute(string name)
        {
            Name = name;
        }
    }
}
