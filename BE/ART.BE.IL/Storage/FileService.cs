using ART.BE.BL.Base;
using ART.BE.BL.Base.Impl;
using ART.BE.BL.ResourceContext.Entities;
using ART.BE.BL.ResourceContext.Services;
using ART.BE.Shared.Exceptions;
using ART.BE.Shared.Utils;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace ART.BE.IL.Storage
{
    public class FileService : CRUDService<UploadedFile>, IFileService
    {
        private readonly CloudinaryStorageService _cloudinaryService;
        private readonly LocalStorageService _localService;

        public FileService(
            ILoggerFactory loggerFactory,
            IUnitOfWork unitOfWork,
            CloudinaryStorageService cloudinaryService,
            LocalStorageService localService) : base(loggerFactory, unitOfWork)
        {
            _cloudinaryService = cloudinaryService;
            _localService = localService;
        }

        public async Task RemoveFileAsync(long fileId)
        {
            var uploadedFile = await _unitOfWork.Repository<UploadedFile>().GetFirstAsync(e => e.Id == fileId);
            if (uploadedFile == null)
            {
                throw CustomException.NotFound(devMsg: "File đang xóa không tồn tại");
            }

            // Xóa file
            if (uploadedFile.IsSavedInCloud)
            {
                await _cloudinaryService.RemoveFileAsync(uploadedFile.SourcePath);
            } 
            else
            {
                _localService.RemoveFile(uploadedFile.SourcePath);
            }

            _unitOfWork.Repository<UploadedFile>().Delete(uploadedFile);
            await _unitOfWork.SaveChangesAsync();
        }

        public async Task<UploadedFile> SaveFileAsync(IFormFile file, bool isPrivate, bool saveToCloud = false)
        {
            var fileBytes = await ConvertUtil.FromIFormFileToBytesAsync(file);
            return await SaveFileAsync(file.FileName, fileBytes, isPrivate, saveToCloud);
        }

        public async Task<UploadedFile> SaveFileAsync(string fileName, string base64, bool isPrivate, bool saveToCloud = false)
        {
            var fileBytes = ConvertUtil.FromBase64ToBytes(base64);
            return await SaveFileAsync(fileName, fileBytes, isPrivate, saveToCloud);
        }

        public async Task<UploadedFile> SaveFileAsync(string fileName, byte[] fileBytes, bool isPrivate, bool saveToCloud = false)
        {
            var uploadedFile = new UploadedFile
            {
                GuidId = Guid.NewGuid(),
                IsPrivate = isPrivate,
                Name = Path.GetFileName(fileName),
                Extension = Path.GetExtension(fileName),
                SizeBytes = fileBytes.Length,
                IsSavedInCloud = saveToCloud
            };

            // Lưu file
            string? savePath = null; 
            if (uploadedFile.IsSavedInCloud)
            {
                savePath = await _cloudinaryService.SaveFileAsync(fileName, fileBytes);
            }
            else
            {
                savePath = await _localService.SaveFileAsync(fileName, fileBytes);
            }

            if (savePath is null)
            {
                throw CustomException.ServerError(devMsg: "Lưu tệp thất bại");
            }

            uploadedFile.SourcePath = savePath;
            _unitOfWork.Repository<UploadedFile>().Add(uploadedFile);
            await _unitOfWork.SaveChangesAsync();
            return uploadedFile;
        }
    }
}
