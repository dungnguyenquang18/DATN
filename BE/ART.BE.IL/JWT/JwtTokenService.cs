using ART.BE.BL.IdentityContext.DTOs;
using ART.BE.BL.IdentityContext.Entities;
using ART.BE.BL.IdentityContext.Services;
using ART.BE.BL.IdentityContext.Utils;
using ART.BE.BL.SystemContext.Services;
using ART.BE.Shared.Utils;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;

namespace ART.BE.IL.JWT
{
    public class JwtTokenService : ITokenService
    {
        private readonly ICacheService _cacheService;
        private readonly ISettingService _settingService;
        private readonly JwtConfig _jwtConfig;

        public JwtTokenService(
            ICacheService cacheService,
            ISettingService settingService,
            IOptions<JwtConfig> jwtConfigOptions)
        {
            _cacheService = cacheService;
            _settingService = settingService;
            _jwtConfig = jwtConfigOptions.Value;
        }

        public async Task<UserTokenDto> IssueToken(User user, List<string> userRoleNames, bool isLogin)
        {
            var setting = await _settingService.GetAllSettingsAsync();
            List<Claim> claims = new()
            {
                new(ClaimTypes.NameIdentifier, user.GuidId.ToString()),
                new(ClaimTypes.Name, user.UserName),
                new(ClaimTypes.Email, user.Email)
            };
            userRoleNames.ForEach(e => claims.Add(new(ClaimTypes.Role, e)));

            byte[] bytes = Encoding.UTF8.GetBytes(EnvUtil.Get(EnvNames.BASE_SECRETKEY));
            SymmetricSecurityKey tokenKey = new(bytes);

            DateTime expireAt = DateTime.UtcNow.AddMinutes(
                setting.GetValue<int>(IdentityConfigKeys.ACCESS_TOKEN_TTL_MIN));

            JwtSecurityToken token = new(
                issuer: _jwtConfig.Issuer,
                audience: _jwtConfig.Audience,
                claims: claims,
                expires: expireAt,
                signingCredentials: new SigningCredentials(tokenKey, SecurityAlgorithms.HmacSha256)
            );

            string accessToken = new JwtSecurityTokenHandler().WriteToken(token);
            string refreshToken = string.Empty;

            var isEnabledRefreshToken = setting.GetValue<bool>(IdentityConfigKeys.IS_ENABLE_REFRESH_TOKEN);
            if (isEnabledRefreshToken)
            {
                refreshToken = GenerateRefreshToken();
                var refreshTokenKey = $"refresh_token:{user.GuidId}";
                var tokenToUserKey = $"token_to_user:{refreshToken}";
                var refreshTokenTTL = TimeSpan.FromMinutes(
                    setting.GetValue<int>(IdentityConfigKeys.REFRESH_TOKEN_TTL_MIN));
                await _cacheService.SetAsync(refreshTokenKey, refreshToken, refreshTokenTTL);
                await _cacheService.SetAsync(tokenToUserKey, user.GuidId.ToString(), refreshTokenTTL);
            }

            return new UserTokenDto
            {
                AccessToken = accessToken,
                RefreshToken = refreshToken,
                Type = "Bearer",
                ExpiresAt = expireAt
            };
        }

        private static string GenerateRefreshToken()
        {
            byte[] bytes = new byte[32];
            using var random = RandomNumberGenerator.Create();
            random.GetBytes(bytes);
            return Convert.ToBase64String(bytes);
        }

        public async Task<ClaimsPrincipal?> ValidateAccessTokenAsync(string accessToken)
        {
            var setting = await _settingService.GetAllSettingsAsync();
            byte[] bytes = Encoding.UTF8.GetBytes(EnvUtil.Get(EnvNames.BASE_SECRETKEY));
            SymmetricSecurityKey key = new(bytes);

            TokenValidationParameters param = new()
            {
                ValidateIssuer = true,
                ValidIssuer = _jwtConfig.Issuer,
                ValidateAudience = true,
                ValidAudience = _jwtConfig.Audience,
                ValidateIssuerSigningKey = true,
                IssuerSigningKey = key,
                ValidateLifetime = false
            };

            try
            {
                ClaimsPrincipal claim = new JwtSecurityTokenHandler().ValidateToken(accessToken, param, out SecurityToken validatedToken);
                if (validatedToken is not JwtSecurityToken jwtToken ||
                    !jwtToken.Header.Alg.Equals(SecurityAlgorithms.HmacSha256, StringComparison.OrdinalIgnoreCase))
                {
                    return null;
                }
                return claim;
            }
            catch
            {
                return null;
            }
        }

        public async Task<bool> ValidateRefreshTokenAsync(string userId, string refreshToken)
        {
            var refreshTokenKey = $"refresh_token:{userId}";
            var (exists, token) = await _cacheService.GetAsync<string>(refreshTokenKey);
            if (!exists || !token!.Equals(refreshToken))
            {
                return false;
            }
            return true;
        }

        public async Task<string?> GetUserIdByRefreshTokenAsync(string refreshToken)
        {
            var tokenToUserKey = $"token_to_user:{refreshToken}";
            var (exists, userId) = await _cacheService.GetAsync<string>(tokenToUserKey);
            return exists ? userId : null;
        }

        public async Task RevokeToken(string accessToken)
        {
            var setting = await _settingService.GetAllSettingsAsync();

            var revokedKey = $"revoked_token:{accessToken}";
            var accessTokenTTL = TimeSpan.FromMinutes(setting.GetValue<int>(IdentityConfigKeys.ACCESS_TOKEN_TTL_MIN));
            await _cacheService.SetAsync(revokedKey, "-", accessTokenTTL);

            ClaimsPrincipal? claim = await ValidateAccessTokenAsync(accessToken);
            if (claim != null)
            {
                var userId = claim.FindFirst(ClaimTypes.NameIdentifier)?.Value;
                if (!string.IsNullOrEmpty(userId))
                {
                    var refreshTokenKey = $"refresh_token:{userId}";
                    await _cacheService.RemoveAsync(refreshTokenKey);
                }
            }
        }

        public async Task<bool> IsRevokedToken(string accessToken)
        {
            var revokedKey = $"revoked_token:{accessToken}";
            return await _cacheService.IsExistAsync<string>(revokedKey);
        }
    }
}
