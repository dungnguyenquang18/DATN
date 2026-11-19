using ART.BE.BL.Base;
using ART.BE.BL.ModelContext.DTOs;
using ART.BE.BL.ModelContext.Entities;

namespace ART.BE.BL.ModelContext.Services
{
    public interface IModelVersionService : ICRUDService<ModelVersion>
    {
        /// <summary>Kích hoạt một phiên bản (các phiên bản khác bị tắt), mỗi lúc chỉ một bản hoạt động</summary>
        Task<ModelVersionDto> ActivateAsync(Guid id);
    }
}
