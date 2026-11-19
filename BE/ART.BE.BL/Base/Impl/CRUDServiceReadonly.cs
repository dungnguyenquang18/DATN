using ART.BE.BL.SystemContext.Services;
using ART.BE.Shared.Base;
using ART.BE.Shared.DTOs;
using ART.BE.Shared.Exceptions;
using ART.BE.Shared.Requests;
using Microsoft.Extensions.Logging;
using System.Linq.Expressions;

namespace ART.BE.BL.Base.Impl
{
    public class CRUDServiceReadonly<TEntity> : BaseService, ICRUDServiceReadonly<TEntity> where TEntity : BaseEntity
    {
        protected readonly IUnitOfWork _unitOfWork;

        public CRUDServiceReadonly(
            ILoggerFactory loggerFactory, 
            IUnitOfWork unitOfWork) : base(loggerFactory)
        {
            _unitOfWork = unitOfWork;
        }

        public async Task<List<TResponse>> GetAsync<TResponse>(Expression<Func<TEntity, bool>>? predicate = null)
        {
            predicate ??= x => true;
            var res = await _unitOfWork.Repository<TEntity>().GetAllAsync<TResponse>(predicate);
            return res;
        }

        public async Task<TResponse?> GetByIdAsync<TResponse>(Guid id)
        {
            var res = await _unitOfWork.Repository<TEntity>().GetFirstAsync<TResponse>(
                predicate: e => e.GuidId == id);
            
            if (res is null)
            {
                throw CustomException.NotFound(
                    userMsg: "Thực thế không tồn tại",
                    devMsg: $"Yêu cầu truy vấn thực thể {typeof(TEntity).Name} không tồn tại với ID = {id}");
            }

            return res;
        }

        public async Task<Paginated<TResponse>> GetPagingAsync<TRequest, TResponse>(TRequest request) where TRequest : PagingRequest<TEntity>
        {
            var filter = request.GetFilter();

            // Build trường orderBy từ request.SortBy nếu có
            Expression<Func<TEntity, object>>? orderBy = null;
            if (!string.IsNullOrWhiteSpace(request.SortBy))
            {
                var param = Expression.Parameter(typeof(TEntity), "e");
                var prop = Expression.PropertyOrField(param, request.SortBy);
                orderBy = Expression.Lambda<Func<TEntity, object>>(Expression.Convert(prop, typeof(object)), param);
            }
            else
            {
                orderBy = e => e.LastModifiedAt;
            }

            var res = await _unitOfWork.Repository<TEntity>().GetPagingAsync<TResponse>(
                predicate: filter,
                pageIndex: request.PageIndex,
                pageSize: request.PageSize,
                orderBy: orderBy,
                asc: request.IsAsc
            );

            return res;
        }
    }
}
