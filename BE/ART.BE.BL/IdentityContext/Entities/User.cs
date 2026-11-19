using ART.BE.BL.IdentityContext.Enums;
using ART.BE.Shared.Base;

namespace ART.BE.BL.IdentityContext.Entities
{
    public class User : BaseEntity
    {
        public string? AvatarUrl { get; set; }
        public string FirstName { get; set; }
        public string LastName { get; set; }
        public string UserName { get; set; }
        public string Email { get; set; }
        public Gender Gender { get; set; }
        public string PasswordHash { get; set; }
        public long? AvatarImageId { get; set; }
        public bool IsEmailActived { get; set; }
        public bool IsLocked { get; set; }
        public long RoleId { get; set; }

        public Role Role { get; set; }
    }
}
