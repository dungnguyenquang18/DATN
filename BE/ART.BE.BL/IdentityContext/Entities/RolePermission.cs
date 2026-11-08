using ART.BE.Shared.Base;

namespace ART.BE.BL.IdentityContext.Entities
{
    public class RolePermission : BaseEntity
    {
        public long RoleId { get; set; }
        public long PermissionId { get; set; }

        public Role? Role { get; set; }
        public Permission? Permission { get; set; }
    }
}
