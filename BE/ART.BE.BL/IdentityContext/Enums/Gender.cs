using System.ComponentModel;

namespace ART.BE.BL.IdentityContext.Enums
{
    public enum Gender
    {
        [Description("Chưa thiết lập")]
        Unknown = 0,

        [Description("Nam")]
        Male = 1,

        [Description("Nữ")]
        Female = 2,

        [Description("Khác")]
        Other = 3
    }

    public static class GenderExtensions
    {
        public static string ToDesc(this Gender gender)
        {
            return gender switch
            {
                Gender.Unknown => "Chưa thiết lập",
                Gender.Male => "Nam",
                Gender.Female => "Nữ",
                Gender.Other => "Khác",
                _ => gender.ToString()
            };
        }  
    }
}
