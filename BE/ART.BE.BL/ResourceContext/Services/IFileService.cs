using ART.BE.BL.ResourceContext.Entities;
using Microsoft.AspNetCore.Http;

namespace ART.BE.BL.ResourceContext.Services
{
    public interface IFileService
    {
        Task<UploadedFile> SaveFileAsync(IFormFile file, bool isPrivate, bool saveToCloud = false);
        Task<UploadedFile> SaveFileAsync(string fileName, string base64, bool isPrivate, bool saveToCloud = false);
        Task<UploadedFile> SaveFileAsync(string fileName, byte[] fileBytes, bool isPrivate, bool saveToCloud = false);
        Task RemoveFileAsync(long fileId);
    }
}
