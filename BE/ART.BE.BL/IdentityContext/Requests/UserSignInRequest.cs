using ART.BE.Shared.Attributes;

namespace ART.BE.BL.IdentityContext.Requests
{
    public class UserSignInRequest
    {
        [AppDisplayName("Tên đăng nhập hoặc email")]
        [AppRequired]
        public string Account { get; set; }

        [AppDisplayName("Mật khẩu")]
        [AppRequired]
        public string Password { get; set; }
    }
}
