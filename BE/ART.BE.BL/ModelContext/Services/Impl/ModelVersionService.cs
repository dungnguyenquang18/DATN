using ART.BE.BL.Base;
using ART.BE.BL.Base.Impl;
using ART.BE.BL.ModelContext.DTOs;
using ART.BE.BL.ModelContext.Entities;
using ART.BE.BL.ModelContext.Requests;
using ART.BE.Shared.Exceptions;
using Mapster;
using Microsoft.Extensions.Logging;

namespace ART.BE.BL.ModelContext.Services.Impl
{
    public class ModelVersionService : CRUDService<ModelVersion>, IModelVersionService
    {
        public ModelVersionService(ILoggerFactory loggerFactory, IUnitOfWork unitOfWork) : base(loggerFactory, unitOfWork)
        {
        }

        protected override async Task BeforeCreateAsync<TCreateRequest>(ModelVersion entity, TCreateRequest request)
        {
            if (request is not ModelVersionCreateRequest r) return;

            var dictionary = await _unitOfWork.Repository<LogDictionary>().GetFirstAsync(d => d.Version == r.DictionaryVersion)
                ?? throw CustomException.BadRequest($"Không có phiên bản từ điển '{r.DictionaryVersion}'");

            entity.DictionaryId = dictionary.Id;
            entity.IsActive = false; // tạo xong phải gọi kích hoạt riêng
        }

        public async Task<ModelVersionDto> ActivateAsync(Guid id)
        {
            var repo = _unitOfWork.Repository<ModelVersion>();
            var target = await repo.GetFirstAsync(m => m.GuidId == id, includes: m => m.Dictionary)
                ?? throw CustomException.NotFound($"Không tìm thấy phiên bản mô hình với ID = {id}");

            if (!target.IsActive)
            {
                await _unitOfWork.BeginTransactionAsync();
                try
                {
                    // tắt các bản khác trước để không vi phạm unique index (chỉ một IsActive = true)
                    var active = await repo.GetAllAsync(m => m.IsActive && m.Id != target.Id);
                    foreach (var m in active) m.IsActive = false;
                    if (active.Count > 0) repo.Update(active.ToArray());
                    await _unitOfWork.SaveChangesAsync();

                    target.IsActive = true;
                    repo.Update(target);
                    await _unitOfWork.SaveChangesAsync();
                    await _unitOfWork.CommitTransactionAsync();
                }
                catch
                {
                    await _unitOfWork.RollbackTransactionAsync();
                    throw;
                }
                _logger.LogInformation("Đã kích hoạt phiên bản mô hình {Name}", target.Name);
            }

            return target.Adapt<ModelVersionDto>();
        }
    }
}
