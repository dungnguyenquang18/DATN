using ART.BE.BL.IdentityContext.Entities;
using ART.BE.BL.IdentityContext.Enums;
using ART.BE.Shared.Attributes;

namespace ART.BE.BL.IdentityContext.Requests
{
    public class UserSignUpRequest
    {
        [AppDisplayName("Tên")]
        [AppLength(0, 50)]
        public string? FirstName { get; set; }

        [AppDisplayName("Họ đệm")]
        [AppLength(0, 50)]
        public string? LastName { get; set; }

        [AppDisplayName("Tên đăng nhập")]
        [Unique(typeof(User), nameof(User.UserName))]
        public string UserName { get; set; }

        [AppDisplayName("Email")]
        [AppRequired]
        [AppEmail]
        [Unique(typeof(User), nameof(User.Email))]
        public string Email { get; set; }

        [AppDisplayName("Giới tính")]
        [AppRequired]
        public Gender Gender { get; set; } = Gender.Male;

        [AppDisplayName("Mật khẩu")]
        [AppPassword]
        public string Password { get; set; }
    }
}
