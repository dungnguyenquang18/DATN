using ART.BE.App.Utils;
using ART.BE.BL.IdentityContext.DTOs;
using ART.BE.App.Base;
using ART.BE.BL.IdentityContext.Entities;
using ART.BE.BL.IdentityContext.Enums;
using ART.BE.BL.IdentityContext.Requests;
using ART.BE.BL.IdentityContext.Services;
using ART.BE.Shared.Attributes;
using ART.BE.Shared.Exceptions;
using Mapster;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace ART.BE.App.Controllers.Api
{
    [Route("api/[controller]")]
    [ApiController]
    public class UsersController : BaseCRUDController<User, UserDto, UserPagingRequest, UserCreateRequest, UserUpdateRequest>
    {
        private readonly IUserService _userService;

        public UsersController(
            ILoggerFactory loggerFactory, 
            IUserService service) : base(loggerFactory, service)
        {
            _userService = service;
        }

        [AllowAnonymous]
        [EnableRateLimiting("login")]
        [HttpPost("sign-in")]
        public async Task<IActionResult> SignIn([FromBody] UserSignInRequest request)
        {
            var result = await _userService.SignInAsync(request);
            if (result?.Token != null)
            {
                var isMobile = ClientUtil.IsMobileClient(Request);
                if (!isMobile)
                {
                    CookieUtil.SetAuthCookies(Response, result.Token);
                    result.Token = null;
                }
                result.Token = null;
            }
            return Ok(result);
        }

        [AllowAnonymous]
        [HttpPost("refresh-token")]
        public async Task<IActionResult> RefreshToken()
        {
            var refreshToken = CookieUtil.GetRefreshToken(Request);
            var accessToken = CookieUtil.GetAccessToken(Request);

            var result = await _userService.RefreshTokenAsync(refreshToken, accessToken);
            var isMobileClient = ClientUtil.IsMobileClient(Request);
            if (isMobileClient)
            {
                return Ok(new
                {
                    expiresAt = result.Token!.ExpiresAt,
                    accessToken = result.Token!.AccessToken,
                    refreshToken = result.Token!.RefreshToken,
                });
            }
            else
            {
                CookieUtil.SetAuthCookies(Response, result.Token!);
                return Ok(new
                {
                    expiresAt = result.Token!.ExpiresAt
                });
            }
        }

        [AllowAnonymous]
        [HttpPost("sign-out")]
        public async Task<IActionResult> SignOutUser()
        {
            var accessToken = CookieUtil.GetAccessToken(Request);
            CookieUtil.ClearAuthCookies(Response);
            await _userService.SignOutAsync(accessToken);
            return Ok();
        }

        [Authorize]
        [HttpGet("me")]
        public async Task<IActionResult> GetMe()
        {
            var userId =  _userService.GetUserIdFromClaimsPrincipal(User);
            if (!userId.HasValue)
            {
                throw CustomException.Unauthorized("Phiên làm việc không hợp lệ.");
            }

            var sessionInfo = await _userService.GetLoginSessionInfoAsync(userId.Value);
            return Ok(sessionInfo);
        }

        [Authorize]
        [HttpPost("change-password")]
        public async Task<IActionResult> ChangePassword([FromBody] UserChangePasswordRequest request)
        {
            var userId = _userService.GetUserIdFromClaimsPrincipal(User);
            if (!userId.HasValue)
            {
                throw CustomException.Unauthorized("Phiên làm việc không hợp lệ.");
            }

            await _userService.ChangePasswordAsync(userId.Value, request);
            return Ok();
        }

        [HttpPut("{id:guid}/toggle-lock")]
        [AppPermission("Users.ToggleLock", "Khóa / Mở khóa tài khoản người dùng", "Users")]
        public async Task<IActionResult> ToggleLock(Guid id)
        {
            await _userService.ToggleLockUserAsync(id);
            return Ok();
        }

        [HttpGet("default-roles")]
        [AppPermission("Users.GetDefaultRoles", "Lấy danh sách quyền mặc định của hệ thống", "Users")]
        public async Task<IActionResult> GetDefaultRoles()
        {
            return Ok(Enum.GetNames<RoleName>());
        }

        [HttpPut("update-with-avatar")]
        public async Task<IActionResult> UpdateUserWithAvatar([FromForm] UserUpdateRequest request)
        {
            var entity = await _service.UpdateAsync(request);
            var res = entity.Adapt<UserDto>();
            return Ok(res);
        }
    }
}
