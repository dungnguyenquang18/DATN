using ART.BE.Shared.Exceptions;
using System.Security.Claims;

namespace ART.BE.Shared.Utils
{
    public class ClaimUtil
    {
        /// <summary>
        /// Lấy tên tài khoản người dùng từ ClaimsPrincipal
        /// </summary>
        public static string GetUserName(ClaimsPrincipal? claims)
        {
            if (claims == null)
            {
                throw new InvalidOperationException("Thông tin người dùng không xác định. Vui lòng đăng nhập để thực hiện chức năng này");
            }
            var userName = claims!.Claims.FirstOrDefault(c => c.Type == "UserName")?.Value;
            return userName!;
        }

        /// <summary>
        /// Lấy UserId từ ClaimsPrincipal
        /// </summary>
        public static Guid? GetUserId(ClaimsPrincipal? claims)
        {
            var userIdClaim = claims.FindFirst(ClaimTypes.NameIdentifier);
            if (userIdClaim == null || !Guid.TryParse(userIdClaim.Value, out Guid userId))
            {
                throw CustomException.Unauthorized("Thông tin người dùng không xác định. Vui lòng đăng nhập để thực hiện chức năng này");
            }
            return userId;
        }

    }
}