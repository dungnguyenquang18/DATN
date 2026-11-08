using ART.BE.App.Base;
using ART.BE.App.Security;
using ART.BE.BL.IdentityContext.Requests;
using ART.BE.BL.IdentityContext.Services;
using Microsoft.AspNetCore.Mvc;

namespace ART.BE.App.Controllers.Api
{
    [Route("api/[controller]")]
    [ApiController]
    public class PermissionsController : BaseApiController
    {
        private readonly IPermissionService _service;
        private readonly PermissionScanner _scanner;

        public PermissionsController(
            ILoggerFactory loggerFactory,
            IPermissionService service,
            PermissionScanner scanner) : base(loggerFactory)
        {
            _service = service;
            _scanner = scanner;
        }

        /// <summary>Vai trò, quyền theo module và ma trận cấp quyền</summary>
        [HttpGet("matrix")]
        public async Task<IActionResult> GetMatrix()
        {
            return Ok(await _service.GetMatrixAsync());
        }

        /// <summary>Đặt lại toàn bộ quyền của một vai trò</summary>
        [HttpPut("roles/{roleId:guid}/permissions")]
        public async Task<IActionResult> SetRolePermissions(Guid roleId, [FromBody] SetRolePermissionsRequest request)
        {
            await _service.SetRolePermissionsAsync(roleId, request.PermissionIds);
            return Ok();
        }

        /// <summary>Cấp / thu hồi một quyền cho một vai trò</summary>
        [HttpPut("{permissionId:guid}/roles/{roleId:guid}")]
        public async Task<IActionResult> SetPermissionGrant(Guid permissionId, Guid roleId, [FromBody] SetPermissionGrantRequest request)
        {
            await _service.SetPermissionGrantAsync(permissionId, roleId, request.Granted);
            return Ok();
        }

        /// <summary>Tạo vai trò mới</summary>
        [HttpPost("roles")]
        public async Task<IActionResult> CreateRole([FromBody] RoleUpsertRequest request)
        {
            return Ok(await _service.CreateRoleAsync(request.RoleName, request.Description));
        }

        /// <summary>Sửa tên / mô tả vai trò</summary>
        [HttpPut("roles/{roleId:guid}")]
        public async Task<IActionResult> UpdateRole(Guid roleId, [FromBody] RoleUpsertRequest request)
        {
            return Ok(await _service.UpdateRoleAsync(roleId, request.RoleName, request.Description));
        }

        /// <summary>Xóa vai trò (không xóa được vai trò hệ thống hoặc đang có người dùng)</summary>
        [HttpDelete("roles/{roleId:guid}")]
        public async Task<IActionResult> DeleteRole(Guid roleId)
        {
            await _service.DeleteRoleAsync(roleId);
            return Ok();
        }

        /// <summary>Quét lại danh sách action (thường chỉ cần khi khởi động ứng dụng)</summary>
        [HttpPost("rescan")]
        public async Task<IActionResult> Rescan()
        {
            return Ok(await _scanner.ScanAsync());
        }
    }
}
