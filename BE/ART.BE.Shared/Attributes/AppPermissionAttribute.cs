using System;

namespace ART.BE.Shared.Attributes
{
    /// <summary>
    /// Tùy chỉnh để check permission cho các action hoặc controller trong ứng dụng.
    /// </summary>
    [AttributeUsage(AttributeTargets.Method | AttributeTargets.Class, AllowMultiple = false, Inherited = true)]
    public class AppPermissionAttribute : Attribute
    {
        public string Code { get; }
        public string Name { get; }
        public string Module { get; }

        public AppPermissionAttribute(string code, string name = "", string module = "")
        {
            Code = code;
            Name = string.IsNullOrWhiteSpace(name) ? code : name;
            Module = module;
        }
    }
}
