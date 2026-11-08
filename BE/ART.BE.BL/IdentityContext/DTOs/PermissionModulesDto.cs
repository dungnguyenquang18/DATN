using ART.BE.BL.IdentityContext.DTOs;

namespace ART.BE.BL.IdentityContext.DTOs
{
    public class PermissionModulesDto
    {
        public string ModuleName { get; set; }
        public List<PermissionDto> Permissions { get; set; } = [];
    }
}
