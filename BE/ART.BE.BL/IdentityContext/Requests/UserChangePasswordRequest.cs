using ART.BE.BL.IdentityContext.Entities;
using ART.BE.Shared.Attributes;
using ART.BE.Shared.Base;

namespace ART.BE.BL.IdentityContext.Requests
{
    public class UserChangePasswordRequest : BaseRequest<User>
    {
        [AppDisplayName("Mật khẩu hiện tại")]
        [AppRequired]
        public string CurrentPass { get; set; }

        [AppDisplayName("Mật khẩu mới")]
        [AppRequired]
        public string NewPass { get; set; }
    }
}
