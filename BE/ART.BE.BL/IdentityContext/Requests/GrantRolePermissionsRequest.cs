using ART.BE.Shared.Attributes;

namespace ART.BE.BL.IdentityContext.Requests
{
    public class GrantRolePermissionsRequest
    {
        [AppDisplayName("ID vai tr�")]
        [AppRequired]
        public Guid RoleId { get; set; }

        public List<Guid> PermissionIds { get; set; } = [];
    }
}
