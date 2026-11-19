using ART.BE.Shared.Base;

namespace ART.BE.BL.IdentityContext.Entities
{
    public class Permission : BaseEntity
    {
        public string PermissionCode { get; set; }
        public string PermissionName { get; set; }
        public string ModuleName { get; set; }
        public bool IsCustom { get; set; }
    }
}
