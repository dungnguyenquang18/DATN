using ART.BE.BL.IdentityContext.DTOs;

namespace ART.BE.BL.IdentityContext.DTOs
{
    public class RoleSummaryDto
    {
        public Guid Id { get; set; }
        public string RoleName { get; set; } = string.Empty;
        public string? Description { get; set; }
        public int UserCount { get; set; }

        /// <summary>Vai trò hệ thống (Admin): luôn có toàn quyền, không chỉnh được</summary>
        public bool IsSuperAdmin { get; set; }
    }

    /// <summary>
    /// Toàn bộ dữ liệu cho màn hình quản lý quyền: vai trò, quyền theo module và ma trận vai trò -> quyền.
    /// Client tự dựng cả hai chế độ xem (vai trò -> quyền, quyền -> vai trò) từ một lần tải này.
    /// </summary>
    public class PermissionMatrixDto
    {
        public List<RoleSummaryDto> Roles { get; set; } = [];
        public List<PermissionModulesDto> Modules { get; set; } = [];

        /// <summary>RoleId -> danh sách PermissionId được cấp</summary>
        public Dictionary<Guid, List<Guid>> Grants { get; set; } = [];
    }
}
