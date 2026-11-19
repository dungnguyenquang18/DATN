using ART.BE.BL.IdentityContext.Entities;
using ART.BE.BL.IdentityContext.Enums;
using ART.BE.Shared.Attributes;
using ART.BE.Shared.Requests;
using System.Text.Json.Serialization;

namespace ART.BE.BL.IdentityContext.Requests
{
    public class UserCreateRequest : CreateRequest<User>
    {
        [AppDisplayName("Tên đăng nhập")]
        [AppRequired]
        [AppLength(3, 50)]
        [Unique(typeof(User), nameof(User.UserName))]
        public string UserName { get; set; } 

        [AppDisplayName("Mật khẩu")]
        [AppLength(6, 100)]
        public string? Password { get; set; }

        [AppDisplayName("Email")]
        [AppRequired]
        [AppEmail]
        [Unique(typeof(User), nameof(User.Email))]
        public string Email { get; set; }

        [AppDisplayName("Tên")]
        [AppLength(0, 50)]
        public string? FirstName { get; set; }

        [AppDisplayName("Họ đệm")]
        [AppLength(0, 50)]
        public string? LastName { get; set; }

        [AppDisplayName("Quyền")]
        [AppRequired]
        public string? RoleName { get; set; }

        [AppDisplayName("Giới tính")]
        [AppRequired]
        [JsonConverter(typeof(JsonStringEnumConverter))]
        public Gender? Gender { get; set; }

        [AppDisplayName("Khóa tài khoản")]
        public bool IsLocked { get; set; } = false;

        [AppDisplayName("Kích hoạt email")]
        public bool IsEmailActived { get; set; } = true;
    }
}
