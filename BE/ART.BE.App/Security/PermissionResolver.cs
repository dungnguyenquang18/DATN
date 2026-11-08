using ART.BE.Shared.Attributes;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Routing;
using System.Collections.Concurrent;
using System.Reflection;

namespace ART.BE.App.Security
{
    public record PermissionInfo(string Code, string Name, string Module);

    /// <summary>
    /// Quy ước quyền của một action (dùng chung cho bộ quét lúc khởi động và filter kiểm tra lúc chạy):
    /// - Chỉ áp dụng cho API ([ApiController]); action [AllowAnonymous] hoặc có [Authorize] riêng thì không thuộc diện kiểm tra quyền.
    /// - Mã quyền mặc định "{Controller}.{Action}" (action kế thừa từ controller cơ sở vẫn ra đúng controller cụ thể);
    ///   có thể ghi đè bằng [AppPermission(code, name, module)] trên action; [AppPermission] trên class chỉ đặt module mặc định.
    /// </summary>
    public static class PermissionResolver
    {
        private static readonly ConcurrentDictionary<string, PermissionInfo?> Cache = new();

        public static PermissionInfo? Resolve(ActionDescriptor descriptor) =>
            Cache.GetOrAdd(descriptor.Id, _ => Build(descriptor));

        private static PermissionInfo? Build(ActionDescriptor d)
        {
            if (d is not ControllerActionDescriptor cad) return null;

            var md = d.EndpointMetadata;
            if (!md.OfType<ApiControllerAttribute>().Any()) return null;
            if (md.OfType<IAllowAnonymous>().Any()) return null;
            if (md.OfType<IAuthorizeData>().Any()) return null;

            var methodAttr = cad.MethodInfo.GetCustomAttribute<AppPermissionAttribute>(true);
            var classAttr = cad.ControllerTypeInfo.GetCustomAttribute<AppPermissionAttribute>(true);

            var module = First(methodAttr?.Module, classAttr?.Module, cad.ControllerName);
            var code = !string.IsNullOrWhiteSpace(methodAttr?.Code) ? methodAttr!.Code : $"{cad.ControllerName}.{cad.ActionName}";

            var title = methodAttr != null && methodAttr.Name != methodAttr.Code ? methodAttr.Name : cad.ActionName;
            var http = md.OfType<HttpMethodMetadata>().FirstOrDefault()?.HttpMethods.FirstOrDefault() ?? "";
            var route = "/" + (cad.AttributeRouteInfo?.Template ?? "").TrimStart('/');
            var name = $"{title} · {http} {route}".Replace("  ", " ").Trim();

            return new PermissionInfo(Cut(code, 150), Cut(name, 255), Cut(module, 100));
        }

        private static string First(params string?[] values) =>
            values.FirstOrDefault(v => !string.IsNullOrWhiteSpace(v)) ?? "Other";

        private static string Cut(string s, int max) => s.Length <= max ? s : s[..max];
    }
}
