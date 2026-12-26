using CloudinaryDotNet;
using CloudinaryDotNet.Actions;
using ART.BE.BL.Base;
using ART.BE.Shared.Utils;
using Microsoft.Extensions.Logging;

namespace ART.BE.IL.Storage
{
    public class CloudinaryStorageService : BaseService
    {
        private readonly Lazy<Cloudinary> _cloudinary;

        public CloudinaryStorageService(
            ILoggerFactory loggerFactory, 
            Lazy<Cloudinary> cloudinary) : base(loggerFactory)
        {
            _cloudinary = cloudinary;
        }

        public async Task<bool> RemoveFileAsync(string filePath)
        {
            var resourceType = GetTypeFromFileName(filePath);
            var appName = EnvUtil.Get("APP_NAME").ToLowerInvariant();
            var folder =
                resourceType == ResourceType.Image ? "images" :
                resourceType == ResourceType.Video ? "videos" : "files";

            string publicId = $"{appName}/{folder}/" + Path.GetFileNameWithoutExtension(filePath);
            var result = await _cloudinary.Value.DeleteResourcesAsync(resourceType, publicId);
            return result.StatusCode == System.Net.HttpStatusCode.OK;
        }

        public async Task<string?> SaveFileAsync(string fileName, byte[] fileBytes)
        {
            try
            {
                var resourceType = GetTypeFromFileName(fileName);
                var appName = EnvUtil.Get("APP_NAME").ToLowerInvariant();

                RawUploadParams? uploadParam = null;
                if (resourceType == ResourceType.Image)
                {
                    uploadParam = new ImageUploadParams
                    {
                        Folder = $"{appName}/images",
                        File = new FileDescription(fileName, new MemoryStream(fileBytes)),
                        Transformation = new Transformation()
                            .Width(1600)
                            .Height(1600)
                            .Crop("limit")
                            .Quality("auto")
                            .FetchFormat("auto")
                    };
                }
                else if (resourceType == ResourceType.Video)
                {
                    uploadParam = new VideoUploadParams
                    {
                        Folder = $"{appName}/videos",
                        File = new FileDescription(fileName, new MemoryStream(fileBytes))
                    };
                }
                else
                {
                    uploadParam = new RawUploadParams
                    {
                        Folder = $"{appName}/files",
                        File = new FileDescription(fileName, new MemoryStream(fileBytes))
                    };
                }    

                var result = await _cloudinary.Value.UploadAsync(uploadParam);
                return result.SecureUrl.ToString();
            }
            catch (Exception ex)
            {
                _logger.LogError("Lưu file remote thất bại:" + ex.Message);
                return null;
            }
        }

        private ResourceType GetTypeFromFileName(string fileName)
        {
            var ext = Path.GetExtension(fileName).ToLowerInvariant();

            if (ext is ".jpg" or ".jpeg" or ".png" or ".gif" or ".webp" or ".bmp" or ".svg" or ".ico")
                return ResourceType.Image;

            if (ext is ".mp4" or ".mov" or ".avi" or ".mkv" or ".webm" or ".mp3" or ".wav")
                return ResourceType.Video;

            return ResourceType.Raw;
        }
    }
}
