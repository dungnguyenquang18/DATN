using ART.BE.BL.Base;
using ART.BE.BL.IdentityContext.DTOs;
using ART.BE.BL.IdentityContext.Entities;
using ART.BE.BL.IdentityContext.Enums;
using ART.BE.BL.IdentityContext.Requests;
using System.Security.Claims;

namespace ART.BE.BL.IdentityContext.Services
{
    public interface IUserService : ICRUDService<User>
    {
        Task SignUpAsync(UserSignUpRequest request);
        Task<UserLoginSessionInfoDto> SignInAsync(UserSignInRequest request);
        Task<UserLoginSessionInfoDto> RefreshTokenAsync(string? refreshToken, string? accessToken);
        Task<UserLoginSessionInfoDto> GetLoginSessionInfoAsync(Guid userId); 
        Task ChangePasswordAsync(Guid userId, UserChangePasswordRequest request);
        Task SignOutAsync(string? accessToken);
        Guid? GetUserIdFromClaimsPrincipal(ClaimsPrincipal principal);
        Task AssignRoleAsync(Guid userId, RoleName roleName);
        Task ToggleLockUserAsync(Guid userId);
        Task InitDefaultAsync();
        Task<bool> IsInRoleAsync(long userId, RoleName roleName);
    }
}
