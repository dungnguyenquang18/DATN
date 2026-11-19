namespace ART.BE.BL.IdentityContext.Requests
{
    /// <summary>Đặt lại toàn bộ danh sách quyền của một vai trò</summary>
    public class SetRolePermissionsRequest
    {
        public List<Guid> PermissionIds { get; set; } = [];
    }

    /// <summary>Cấp hoặc thu hồi một quyền cho một vai trò</summary>
    public class SetPermissionGrantRequest
    {
        public bool Granted { get; set; }
    }

    /// <summary>Tạo / sửa vai trò</summary>
    public class RoleUpsertRequest
    {
        /// <summary>Mã vai trò: chữ, số, gạch dưới/gạch nối, 2-50 ký tự</summary>
        public string RoleName { get; set; } = string.Empty;
        public string? Description { get; set; }
    }
}
