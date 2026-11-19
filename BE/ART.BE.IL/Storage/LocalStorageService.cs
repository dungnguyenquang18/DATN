using ART.BE.BL.Base;
using Microsoft.Extensions.Logging;
namespace ART.BE.IL.Storage
{
    public class LocalStorageService : BaseService
    {
        public LocalStorageService(
            ILoggerFactory loggerFactory) : base(loggerFactory)
        {
        }

        public void RemoveFile(string fileUrl)
        {
            var checkPath = Path.Combine(AppContext.BaseDirectory, fileUrl[1..]);
            if (File.Exists(checkPath))
                File.Delete(checkPath);
        }

        public async Task<string?> SaveFileAsync(string fileName, byte[] fileBytes, bool isPrivate = true)
        {
            try
            {
                var year = DateTime.UtcNow.ToString("yyyy");
                var month = DateTime.UtcNow.ToString("MM");
                var day = DateTime.UtcNow.ToString("dd");
                var folderName = isPrivate ? "uploads/private" : "uploads/public";
                var filePath = $"/{folderName}/{year}/{month}/{day}/{fileName}";

                var absolutePhysicalPath = Path.Combine(AppContext.BaseDirectory, filePath[1..]);
                var destFolder = Path.GetDirectoryName(absolutePhysicalPath);
                if (!string.IsNullOrEmpty(destFolder) && !Directory.Exists(destFolder))
                {
                    Directory.CreateDirectory(destFolder);
                }

                await using var stream = new FileStream(
                    absolutePhysicalPath,
                    FileMode.CreateNew,
                    FileAccess.Write,
                    FileShare.None
                );
                await stream.WriteAsync(fileBytes);

                return filePath;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Lưu file cục bộ thất bại");
                return null;
            }
        }
    }
}
