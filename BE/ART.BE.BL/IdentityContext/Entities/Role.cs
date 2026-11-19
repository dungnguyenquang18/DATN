using ART.BE.Shared.Base;

namespace ART.BE.BL.IdentityContext.Entities
{
    public class Role : BaseEntity
    {
        public string RoleName { get; set; }
        public string? Description { get; set; }
    }
}
