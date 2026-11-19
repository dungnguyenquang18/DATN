using ART.BE.Shared.Exceptions;
using ART.BE.BL.SystemContext.Services;
using ART.BE.Shared.Base;
using ART.BE.Shared.Requests;
using Mapster;
using Microsoft.Extensions.Logging;

namespace ART.BE.BL.Base.Impl
{
    public class CRUDService<TEntity> : CRUDServiceReadonly<TEntity>, ICRUDService<TEntity> where TEntity : BaseEntity
    {
        public CRUDService(
            ILoggerFactory loggerFactory, 
            IUnitOfWork unitOfWork) : base(loggerFactory, unitOfWork)
        {
        }

        #region Lifecycle Hooks

        protected virtual Task BeforeCreateAsync<TCreateRequest>(TEntity entity, TCreateRequest request) where TCreateRequest : CreateRequest<TEntity> => Task.CompletedTask;
        protected virtual Task AfterCreateAsync<TCreateRequest>(TEntity entity, TCreateRequest request) where TCreateRequest : CreateRequest<TEntity> => Task.CompletedTask;
        protected virtual Task BeforeUpdateAsync<TUpdateRequest>(TEntity entity, TUpdateRequest request) where TUpdateRequest : UpdateRequest<TEntity> => Task.CompletedTask;
        protected virtual Task AfterUpdateAsync<TUpdateRequest>(TEntity entity, TUpdateRequest request) where TUpdateRequest : UpdateRequest<TEntity> => Task.CompletedTask;
        protected virtual Task BeforeDeleteAsync(List<TEntity> deletedEntities) => Task.CompletedTask;
        protected virtual Task AfterDeleteAsync(List<TEntity> deletedEntities) => Task.CompletedTask;

        #endregion

        public async Task<TEntity> CreateAsync<TCreateRequest>(TCreateRequest request) where TCreateRequest : CreateRequest<TEntity>
        {
            var newEntity = request.Adapt<TEntity>();
            newEntity.GuidId = Guid.NewGuid();
            await BeforeCreateAsync(newEntity, request);
            _unitOfWork.Repository<TEntity>().Add(newEntity);
            await _unitOfWork.SaveChangesAsync();
            await AfterCreateAsync(newEntity, request);

            _logger.LogInformation("Tạo mới {EntityType} thành công, ID = {EntityId}", typeof(TEntity).Name, newEntity.Id);

            return newEntity;
        }

        public async Task<List<TEntity>> DeleteAsync<TDeleteRequest>(TDeleteRequest request) where TDeleteRequest : DeleteRequest
        {
            var deleteEntities = await _unitOfWork.Repository<TEntity>().GetAllAsync(e => request.DeleteIds.Contains(e.GuidId));

            if (deleteEntities.Count != request.DeleteIds.Count)
            {
                throw CustomException.NotFound($"Tồn tại đối tượng không xác định trong danh sách cần xóa.");
            }

            await BeforeDeleteAsync(deleteEntities);
            _unitOfWork.Repository<TEntity>().Delete(deleteEntities.ToArray());
            await _unitOfWork.SaveChangesAsync();
            await AfterDeleteAsync(deleteEntities);

            _logger.LogInformation("Xóa {Count} {EntityType} thành công, IDs = {IDs}", deleteEntities.Count, typeof(TEntity).Name, string.Join(", ", request.DeleteIds));
            
            return deleteEntities;
        }

        public async Task<TEntity> UpdateAsync<TUpdateRequest>(TUpdateRequest request) where TUpdateRequest : UpdateRequest<TEntity>
        {
            if (request.Id == Guid.Empty)
            {
                throw CustomException.BadRequest("Dữ liệu định danh đối tượng không hợp lệ");
            }

            var updateEntity = await _unitOfWork.Repository<TEntity>().GetFirstAsync(e => e.GuidId == request.Id);
            if (updateEntity == null)
            {
                throw CustomException.NotFound($"Không tìm thấy {typeof(TEntity).Name} với ID = {request.Id}");
            }

            request.Adapt(updateEntity);
            await BeforeUpdateAsync(updateEntity, request);
            _unitOfWork.Repository<TEntity>().Update(updateEntity);
            await _unitOfWork.SaveChangesAsync();
            await AfterUpdateAsync(updateEntity, request);

            _logger.LogInformation($"Cập nhật {typeof(TEntity).Name} thành công, ID = {updateEntity.Id}");

            return updateEntity;
        }
    }
}
