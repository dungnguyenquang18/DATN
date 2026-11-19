namespace ART.BE.BL.IdentityContext.DTOs
{
    /// <summary>
    /// Lớp chưa thông tin về token JWT, bao gồm access token, refresh token, loại token và thời gian hết hạn.
    /// </summary>
    public class UserTokenDto
    {
        public string AccessToken { get; set; }
        public string RefreshToken { get; set; }
        public string Type { get; set; } = "Bearer";
        public DateTime ExpiresAt { get; set; }
    }
}
