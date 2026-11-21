using ART.BE.BL.IdentityContext.DTOs;
using ART.BE.BL.IdentityContext.Entities;
using System.Security.Claims;

namespace ART.BE.BL.IdentityContext.Services
{
    public interface ITokenService
    {
        Task<UserTokenDto> IssueToken(User user, List<string> userRoleNames, bool isLogin);
        Task<ClaimsPrincipal?> ValidateAccessTokenAsync(string accessToken);
        Task<bool> ValidateRefreshTokenAsync(string userId, string refreshToken);
        Task<string?> GetUserIdByRefreshTokenAsync(string refreshToken);
        Task RevokeToken(string accessToken);
        Task<bool> IsRevokedToken(string accessToken);
    }
}
