using ART.BE.BL.IdentityContext.Entities;
using ART.BE.BL.IdentityContext.Enums;
using ART.BE.Shared.Base;
using System.Text.Json.Serialization;

namespace ART.BE.BL.IdentityContext.DTOs
{
    public class UserDto : BaseResponse<User>
    {
        public Guid Id { get; set; }
        public string FirstName { get; set; }
        public string LastName { get; set; }
        public string UserName { get; set; }
        public string Email { get; set; }

        [JsonConverter(typeof(JsonStringEnumConverter))]
        public Gender Gender { get; set; }
        public string? AvatarUrl { get; set; }
        public bool IsEmailActived { get; set; }
        public bool IsLocked { get; set; }
        public string RoleName { get; set; }
    }
}
