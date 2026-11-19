namespace ART.BE.BL.IdentityContext.DTOs
{
    public class UserLoginSessionInfoDto
    {
        public Guid Id { get; set; }
        public string FirstName { get; set; }
        public string LastName { get; set; }
        public string UserName { get; set; }
        public string Email { get; set; }
        public string AvatarImageUrl { get; set; }
        public string[] Roles { get; set; } = [];
        public UserTokenDto? Token { get; set; }
    }
}
