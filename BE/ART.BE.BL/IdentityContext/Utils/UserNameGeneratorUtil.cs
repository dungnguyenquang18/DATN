using ART.BE.BL.IdentityContext.Enums;

namespace ART.BE.BL.IdentityContext.Utils
{
    public static class UserNameGeneratorUtil
    {
        // Danh sách Họ nổi tiếng dùng chung cho cả Nam và Nữ
        private static readonly string[] PopularLastNames = [
            "Nguyễn", "Trần", "Lê", "Phạm", "Hoàng", "Huỳnh", "Vũ", "Võ",
            "Đặng", "Bùi", "Đỗ", "Hồ", "Ngô", "Dương", "Lý"
        ];

        // Danh sách Đệm nổi tiếng dành cho Nam
        private static readonly string[] MaleMiddleNames = [
            "Văn", "Hữu", "Đình", "Thành", "Minh", "Quang", "Đức", "Gia", "Công", "Quốc"
        ];

        // Danh sách Đệm nổi tiếng dành cho Nữ
        private static readonly string[] FemaleMiddleNames = [
            "Thị", "Ngọc", "Thu", "Phương", "Khánh", "Thanh", "Như", "Mai", "Mỹ", "Anh"
        ];

        // Danh sách Tên nổi tiếng dành cho Nam
        private static readonly string[] MaleFirstNames = [
            "Hùng", "Cường", "Dũng", "Nam", "Hải", "Phong", "Tuấn", "Long",
            "Bình", "Đạt", "Kiên", "Sơn", "Trung", "Huy", "Việt"
        ];

        // Danh sách Tên nổi tiếng dành cho Nữ
        private static readonly string[] FemaleFirstNames = [
            "Hương", "Hoa", "Linh", "Trang", "Hằng", "Nhung", "Thảo", "Trinh",
            "Tú", "Mai", "Lan", "Vy", "Yến", "Phương", "Hà"
        ];

        private static readonly Random RandomGenerator = new();

        /// <summary>
        /// Sinh tự động Họ đệm và Tên mặc định dựa vào Giới tính
        /// </summary>
        public static (string LastName, string FirstName) GenerateDefaultName(Gender gender)
        {
            var randomLastName = PopularLastNames[RandomGenerator.Next(PopularLastNames.Length)];
            
            bool isFemale = gender == Gender.Female;
            var middleNameList = isFemale ? FemaleMiddleNames : MaleMiddleNames;
            var firstNameList = isFemale ? FemaleFirstNames : MaleFirstNames;

            var randomMiddleName = middleNameList[RandomGenerator.Next(middleNameList.Length)];
            var randomFirstName = firstNameList[RandomGenerator.Next(firstNameList.Length)];

            var generatedLastName = $"{randomLastName} {randomMiddleName}";
            return (generatedLastName, randomFirstName);
        }
    }
}
