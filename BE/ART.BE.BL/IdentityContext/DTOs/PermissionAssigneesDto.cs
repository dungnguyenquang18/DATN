namespace ART.BE.BL.IdentityContext.DTOs
{
    public class PermissionAssigneeRoleDto
    {
        public Guid Id { get; set; }
        public string RoleName { get; set; } = string.Empty;
        public string? Description { get; set; }
    }

    public class PermissionAssigneeUserDto
    {
        public Guid Id { get; set; }
        public string UserName { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public Guid RoleId { get; set; }
        public string RoleName { get; set; } = string.Empty;
    }

    public class PermissionAssigneesDto
    {
        public List<PermissionAssigneeRoleDto> Roles { get; set; } = new();
        public List<PermissionAssigneeUserDto> Users { get; set; } = new();
    }
}
