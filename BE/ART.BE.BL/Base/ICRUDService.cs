using ART.BE.Shared.Base;
using ART.BE.Shared.DTOs;
using ART.BE.Shared.Requests;
using System.Linq.Expressions;

namespace ART.BE.BL.Base
{
    public interface ICRUDServiceReadonly<TEntity> where TEntity : BaseEntity
    {
        Task<Paginated<TResponse>> GetPagingAsync<TRequest, TResponse>(TRequest request) where TRequest : PagingRequest<TEntity>;
        Task<List<TResponse>> GetAsync<TResponse>(Expression<Func<TEntity, bool>>? predicate = null);
        Task<TResponse?> GetByIdAsync<TResponse>(Guid id);
    }

    public interface ICRUDService<TEntity> : ICRUDServiceReadonly<TEntity> where TEntity : BaseEntity
    {
        Task<TEntity> CreateAsync<TCreateRequest>(TCreateRequest request) where TCreateRequest : CreateRequest<TEntity>;
        Task<TEntity> UpdateAsync<TUpdateRequest>(TUpdateRequest request) where TUpdateRequest : UpdateRequest<TEntity>;
        Task<List<TEntity>> DeleteAsync<TDeleteRequest>(TDeleteRequest request) where TDeleteRequest : DeleteRequest;
    }
}