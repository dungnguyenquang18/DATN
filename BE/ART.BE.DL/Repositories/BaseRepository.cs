using ART.BE.BL.Base;
using ART.BE.Shared.Base;
using ART.BE.Shared.DTOs;
using Mapster;
using Microsoft.EntityFrameworkCore;
using System.Linq.Expressions;

namespace ART.BE.DL.Repositories
{
    public class BaseRepository<TEntity> : IBaseRepository<TEntity> where TEntity : BaseEntity
    {
        protected readonly AppDbContext _context;

        public BaseRepository(AppDbContext context)
        {
            _context = context;
        }

        public void Add(params TEntity[] entities)
        {
            foreach (var entity in entities)
            {
                if (entity.GuidId == Guid.Empty)
                {
                    entity.GuidId = Guid.NewGuid();
                }
            }
            _context.Set<TEntity>().AddRange(entities);
        }

        public async Task<int> CountAsync(Expression<Func<TEntity, bool>>? predicate = null)
        {
            var query = _context.Set<TEntity>().AsNoTracking();
            if (predicate != null)
            {
                return await query.CountAsync(predicate);
            }
            return await query.CountAsync();
        }

        public void Delete(params TEntity[] entities)
        {
            _context.Set<TEntity>().RemoveRange(entities);
        }

        public async Task<bool> ExistsAsync(Expression<Func<TEntity, bool>> predicate)
        {
            var query = _context.Set<TEntity>().AsNoTracking();
            return await query.AnyAsync(predicate);
        }

        public async Task<List<TEntity>> GetAllAsync(Expression<Func<TEntity, bool>> predicate, int? pageIndex = null, int? pageSize = null, Expression<Func<TEntity, object>>? orderBy = null, bool? asc = null, params Expression<Func<TEntity, object>>[] includes)
        {
            var query = _context.Set<TEntity>().Where(predicate);

            // Sắp xếp
            if (orderBy is not null && asc.HasValue)
            {
                if (asc.Value)
                {
                    query = query.OrderBy(orderBy);
                }
                else
                {
                    query = query.OrderByDescending(orderBy);
                }
            }

            // Phân trang
            if (pageIndex.HasValue && pageSize.HasValue)
            {
                var skipCount = Math.Max(0, (pageIndex.Value - 1) * pageSize.Value);
                query = query.Skip(skipCount).Take(pageSize.Value);
            }

            if (includes.Any())
            {
                foreach (var include in includes)
                {
                    query = query.Include(include);
                }
            }

            return await query.ToListAsync();
        }

        public async Task<List<TResult>> GetAllAsync<TResult>(Expression<Func<TEntity, bool>> predicate, Expression<Func<TEntity, TResult>>? selector = null, int? pageIndex = null, int? pageSize = null, Expression<Func<TEntity, object>>? orderBy = null, bool? asc = null)
        {
            var query = _context.Set<TEntity>().AsNoTracking().Where(predicate);

            // Sắp xếp
            if (orderBy is not null && asc.HasValue)
            {
                if (asc.Value)
                {
                    query = query.OrderBy(orderBy);
                }
                else
                {
                    query = query.OrderByDescending(orderBy);
                }
            }

            // Phân trang
            if (pageIndex.HasValue && pageSize.HasValue)
            {
                var skipCount = Math.Max(0, (pageIndex.Value - 1) * pageSize.Value);
                query = query.Skip(skipCount).Take(pageSize.Value);
            }

            if (selector != null)
            {
                return await query.Select(selector).ToListAsync();
            }

            return await query.ProjectToType<TResult>().ToListAsync();
        }

        public async Task<TEntity?> GetFirstAsync(Expression<Func<TEntity, bool>> predicate, params Expression<Func<TEntity, object>>[] includes)
        {
            var query = _context.Set<TEntity>().AsNoTracking().Where(predicate);

            if (includes.Any())
            {
                foreach (var include in includes)
                {
                    query = query.Include(include);
                }
            }

            return await query.FirstOrDefaultAsync();
        }

        public async Task<TResult?> GetFirstAsync<TResult>(Expression<Func<TEntity, bool>> predicate, Expression<Func<TEntity, TResult>>? selector = null)
        {
            var query = _context.Set<TEntity>().AsNoTracking().Where(predicate);
            if (selector != null)
            {
                return await query.Select(selector).FirstOrDefaultAsync();
            }
            return await query.ProjectToType<TResult>().FirstOrDefaultAsync();
        }

        public async Task<Paginated<TResult>> GetPagingAsync<TResult>(Expression<Func<TEntity, bool>> predicate, int pageIndex, int pageSize, Expression<Func<TEntity, object>>? orderBy = null, bool asc = false, Expression<Func<TEntity, TResult>>? selector = null)
        {
            var query = _context.Set<TEntity>().AsNoTracking().Where(predicate);

            // Sắp xếp
            if (orderBy != null)
            {
                if (asc)
                {
                    query = query.OrderBy(orderBy);
                }
                else
                {
                    query = query.OrderByDescending(orderBy);
                }
            }

            // Phân trang
            var total = await query.CountAsync();
            var skipCount = Math.Max(0, (pageIndex - 1) * pageSize);
            var pagedQuery = query.Skip(skipCount).Take(pageSize);

            List<TResult> items;
            if (selector != null)
            {
                items = await pagedQuery.Select(selector).ToListAsync();
            }
            else
            {
                items = await pagedQuery.ProjectToType<TResult>().ToListAsync();
            }

            return new Paginated<TResult>
            {
                Items = items,
                PageIndex = pageIndex,
                PageSize = pageSize,
                TotalItems = total
            };
        }

        public void Update(params TEntity[] entities)
        {
            _context.Set<TEntity>().UpdateRange(entities);
        }
    }
}
