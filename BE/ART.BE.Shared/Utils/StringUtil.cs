using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace ART.BE.Shared.Utils
{
    public class StringUtil
    {
        public static string RandomPass(int length)
        {
            const string source = "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789!@#%&*";
            var result = new char[length];

            for (int i = 0; i < length; i++)
            {
                int index = RandomNumberGenerator.GetInt32(source.Length);
                result[i] = source[index];
            }

            return new string(result);
        }

        public static string HashPassword(string password)
        {
            var secretKey = EnvUtil.Get(EnvNames.BASE_SECRETKEY);
            using var hasher = new HMACSHA256(Encoding.UTF8.GetBytes(secretKey));
            byte[] bytes = hasher.ComputeHash(Encoding.UTF8.GetBytes(password));
            StringBuilder sb = new();
            foreach (byte b in bytes)
            {
                sb.Append(b.ToString("x2"));
            }
            return sb.ToString();
        }

        /// <summary>
        /// Loại bỏ dấu tiếng Việt và ký tự đặc biệt, chuyển về chữ thường
        /// </summary>
        public static string RemoveDiacritics(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return string.Empty;

            var normalizedString = text.Normalize(NormalizationForm.FormD);
            var stringBuilder = new StringBuilder();

            foreach (var c in normalizedString)
            {
                var unicodeCategory = CharUnicodeInfo.GetUnicodeCategory(c);
                if (unicodeCategory != UnicodeCategory.NonSpacingMark)
                {
                    stringBuilder.Append(c);
                }
            }

            var result = stringBuilder.ToString().Normalize(NormalizationForm.FormC)
                .Replace('đ', 'd').Replace('Đ', 'D');

            var cleanSb = new StringBuilder();
            foreach (var c in result)
            {
                if (char.IsLetterOrDigit(c))
                {
                    cleanSb.Append(char.ToLowerInvariant(c));
                }
            }

            return cleanSb.ToString();
        }
    }
}
