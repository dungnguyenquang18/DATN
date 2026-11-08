using ART.BE.Shared.Exceptions;

namespace ART.BE.Shared.Exceptions
{
    public class CustomException : Exception
    {
        public string UserMsg { get; set; }

        public CustomException(string userMsg, string devMsg) : base(devMsg)
        {
            UserMsg = userMsg;
        }

        public static BadRequestException BadRequest(string? userMsg = null, string? devMsg = null)
        {
            devMsg = $"[Validation] {devMsg ?? userMsg ?? "Chưa thêm thông báo lỗi"}";
            userMsg ??= "Đã có lỗi xảy ra, vui lòng thử lại sau!";
            return new BadRequestException(userMsg, devMsg);
        }

        public static DatabaseException Database(string? userMsg = null, string? devMsg = null)
        {
            devMsg = $"[Database] {devMsg ?? userMsg ?? "Chưa thêm thông báo lỗi"}";
            userMsg ??= "Đã có lỗi xảy ra, vui lòng thử lại sau!";
            return new DatabaseException(userMsg, devMsg);
        }

        public static ForbiddenException Forbidden(string? userMsg = null, string? devMsg = null)
        {
            devMsg = $"[Forbidden] {devMsg ?? userMsg ?? "Chưa thêm thông báo lỗi"}";
            userMsg ??= "Đã có lỗi xảy ra, vui lòng thử lại sau!";
            return new ForbiddenException(userMsg, devMsg);
        }

        public static NotFoundException NotFound(string? userMsg = null, string? devMsg = null)
        {
            devMsg = $"[NotFound] {devMsg ?? userMsg ?? "Chưa thêm thông báo lỗi"}";
            userMsg ??= "Đã có lỗi xảy ra, vui lòng thử lại sau!";
            return new NotFoundException(userMsg, devMsg);
        }

        public static ServerErrorException ServerError(string? userMsg = null, string? devMsg = null)
        {
            devMsg = $"[ServerError] {devMsg ?? userMsg ?? "Chưa thêm thông báo lỗi"}";
            userMsg ??= "Đã có lỗi xảy ra, vui lòng thử lại sau!";
            return new ServerErrorException(userMsg, devMsg);
        }

        public static UnauthorizedException Unauthorized(string? userMsg = null, string? devMsg = null)
        {
            devMsg = $"[Auth] {devMsg ?? userMsg ?? "Chưa thêm thông báo lỗi"}";
            userMsg ??= "Đã có lỗi xảy ra, vui lòng thử lại sau!";
            return new UnauthorizedException(userMsg, devMsg);
        }

        public static MvcViewException MvcViewException(string? userMsg = null, string? devMsg = null, string? redirectTo = null)
        {
            userMsg ??= "Đã có lỗi xảy ra, vui lòng thử lại sau!";

            redirectTo ??= "/";
            redirectTo += $"?msg={Uri.EscapeDataString(userMsg)}";

            return new MvcViewException(userMsg, devMsg, redirectTo);
        }
    }
}
