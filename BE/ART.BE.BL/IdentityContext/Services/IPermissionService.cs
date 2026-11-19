using ART.BE.BL.IdentityContext.DTOs;

namespace ART.BE.BL.IdentityContext.Services
{
    /// <summary>
    /// Phân quyền theo vai trò. Danh sách quyền (permission) được quét tự động từ các action của API khi ứng dụng khởi động;
    /// vai trò Admin luôn có toàn quyền, các vai trò khác chỉ có những quyền được cấp.
    /// </summary>
    public interface IPermissionService
    {
        /// <summary>Vai trò, quyền theo module và ma trận cấp quyền</summary>
        Task<PermissionMatrixDto> GetMatrixAsync();

        /// <summary>Đặt lại toàn bộ quyền của một vai trò</summary>
        Task SetRolePermissionsAsync(Guid roleId, List<Guid> permissionIds);

        /// <summary>Cấp / thu hồi một quyền cho một vai trò</summary>
        Task SetPermissionGrantAsync(Guid permissionId, Guid roleId, bool granted);

        /// <summary>Tạo vai trò mới (chưa có quyền nào)</summary>
        Task<RoleSummaryDto> CreateRoleAsync(string roleName, string? description);

        /// <summary>Sửa mô tả / đổi tên vai trò (vai trò hệ thống Admin, User chỉ sửa được mô tả)</summary>
        Task<RoleSummaryDto> UpdateRoleAsync(Guid roleId, string roleName, string? description);

        /// <summary>Xóa vai trò: không xóa được vai trò hệ thống hoặc vai trò còn người dùng</summary>
        Task DeleteRoleAsync(Guid roleId);

        /// <summary>Người dùng (theo danh sách vai trò) có quyền với mã này không</summary>
        Task<bool> HasPermissionAsync(IEnumerable<string> roleNames, string permissionCode);
    }
}
