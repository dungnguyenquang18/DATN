using ART.BE.Shared.Base;

namespace ART.BE.BL.IdentityContext.Entities
{
    public class UserPermission : BaseEntity
    {
        public long UserId { get; set; }
        public long PermissionId { get; set; }
        public bool IsGranted { get; set; } = true;

        public User? User { get; set; }
        public Permission? Permission { get; set; }
    }
}
