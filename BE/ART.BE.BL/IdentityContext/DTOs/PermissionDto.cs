namespace ART.BE.BL.IdentityContext.DTOs
{
    public class PermissionDto
    {
        public Guid Id { get; set; }
        public string PermissionCode { get; set; }
        public string PermissionName { get; set; }
        public string ModuleName { get; set; }
        public bool IsCustom { get; set; }
    }
}
