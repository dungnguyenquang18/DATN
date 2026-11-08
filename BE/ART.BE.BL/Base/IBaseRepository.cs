using ART.BE.Shared.Base;
using ART.BE.Shared.DTOs;
using System.Linq.Expressions;

namespace ART.BE.BL.Base
{
    /// <summary>
    /// Repository cho toàn bộ thao tác với CSDL, bao gồm các thao tác CRUD cơ bản và các thao tác truy vấn dữ liệu.
    /// </summary>
    /// <typeparam name="TEntity"></typeparam>
    public interface IBaseRepository<TEntity> where TEntity : BaseEntity
    {
        Task<TEntity?> GetFirstAsync(
            Expression<Func<TEntity, bool>> predicate,
            params Expression<Func<TEntity, object>>[] includes);

        Task<TResult?> GetFirstAsync<TResult>(
            Expression<Func<TEntity, bool>> predicate,
            Expression<Func<TEntity, TResult>>? selector = null);

        Task<List<TEntity>> GetAllAsync(
            Expression<Func<TEntity, bool>> predicate,
            int? pageIndex = null,
            int? pageSize = null,
            Expression<Func<TEntity, object>>? orderBy = null,
            bool? asc = null,
            params Expression<Func<TEntity, object>>[] includes);

        Task<List<TResult>> GetAllAsync<TResult>(
            Expression<Func<TEntity, bool>> predicate,
            Expression<Func<TEntity, TResult>>? selector = null,
            int? pageIndex = null,
            int? pageSize = null,
            Expression<Func<TEntity, object>>? orderBy = null,
            bool? asc = null);

        Task<Paginated<TResult>> GetPagingAsync<TResult>(
            Expression<Func<TEntity, bool>> predicate,
            int pageIndex,
            int pageSize,
            Expression<Func<TEntity, object>>? orderBy = null,
            bool asc = false,
            Expression<Func<TEntity, TResult>>? selector = null);

        Task<bool> ExistsAsync(Expression<Func<TEntity, bool>> predicate);
        Task<int> CountAsync(Expression<Func<TEntity, bool>>? predicate = null);
        void Add(params TEntity[] entities);
        void Update(params TEntity[] entities);
        void Delete(params TEntity[] entities);
    }
}
