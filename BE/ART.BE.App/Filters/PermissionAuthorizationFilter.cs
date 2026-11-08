using ART.BE.App.Security;
using ART.BE.BL.IdentityContext.Services;
using ART.BE.Shared.Exceptions;
using Microsoft.AspNetCore.Mvc.Filters;
using System.Security.Claims;

namespace ART.BE.App.Filters
{
    /// <summary>
    /// Filter toàn cục: mọi action API (trừ [AllowAnonymous] và action có [Authorize] riêng) phải đăng nhập
    /// và vai trò của người dùng phải được cấp quyền tương ứng. Vai trò Admin luôn được qua.
    /// </summary>
    public class PermissionAuthorizationFilter(IPermissionService permissions) : IAsyncAuthorizationFilter
    {
        public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
        {
            var info = PermissionResolver.Resolve(context.ActionDescriptor);
            if (info == null) return;

            var user = context.HttpContext.User;
            if (user.Identity?.IsAuthenticated != true)
                throw CustomException.Unauthorized();

            var roles = user.FindAll(ClaimTypes.Role).Select(c => c.Value).ToList();
            if (!await permissions.HasPermissionAsync(roles, info.Code))
                throw CustomException.Forbidden("Bạn không có quyền thực hiện thao tác này");
        }
    }
}
