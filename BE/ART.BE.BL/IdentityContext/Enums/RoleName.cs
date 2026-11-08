using System.ComponentModel;

namespace ART.BE.BL.IdentityContext.Enums
{
    public enum RoleName
    {
        [Description("QTV")]
        Admin,

        [Description("Người dùng")]
        User,
    }

    public static class RoleNameExtensions
    {
        public static string ToDesc(this RoleName roleName)
        {
            return roleName switch
            {
                RoleName.Admin => "Quản trị viên",
                RoleName.User => "Người dùng",
                _ => roleName.ToString()
            };
        }
    }
}
