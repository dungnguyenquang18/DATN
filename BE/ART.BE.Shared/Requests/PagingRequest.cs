using ART.BE.Shared.Base;
using ART.BE.Shared.Utils;
using LinqKit;
using System.Linq.Expressions;

namespace ART.BE.Shared.Requests
{
    /// <summary>
    /// Request phân trang
    /// </summary>
    public class PagingRequest
    {
        public int PageIndex { get; set; } = 1;
        public int PageSize { get; set; } = 50;
        public string? SortBy { get; set; }
        public bool IsAsc { get; set; } = false;
    }

    /// <summary>
    /// Request phân trang có filter theo entity
    /// </summary>
    /// <typeparam name="TEntity"></typeparam>
    public class PagingRequest<TEntity> : PagingRequest where TEntity : BaseEntity
    {
        public string? Search { get; set; }

        public virtual Expression<Func<TEntity, bool>> GetFilter()
        {
            var filter = PredicateBuilder.New<TEntity>(true);

            if (!string.IsNullOrEmpty(Search))
            {
                filter = filter.And(BuildFilterForAllStringProp<TEntity>(Search));
            }

            return filter;
        }

        private Expression<Func<T, bool>> BuildFilterForAllStringProp<T>(string searchKey)
        {
            var properties = EntityPropUtil.GetStringProperties(typeof(T));
            var filter = PredicateBuilder.New<T>(false); // khởi tạo false để Or dồn vào

            if (properties.Length == 0)
                return PredicateBuilder.New<T>(true); // không có field string nào -> không filter

            var param = Expression.Parameter(typeof(T), "e");
            var searchConstant = Expression.Constant(searchKey, typeof(string));
            var containsMethod = typeof(string).GetMethod("Contains", new[] { typeof(string) })!;

            foreach (var prop in properties)
            {
                var propertyAccess = Expression.Property(param, prop);
                var notNull = Expression.NotEqual(propertyAccess, Expression.Constant(null, typeof(string)));
                var contains = Expression.Call(propertyAccess, containsMethod, searchConstant);
                var safeContains = Expression.AndAlso(notNull, contains); // tránh NullReferenceException

                var lambda = Expression.Lambda<Func<T, bool>>(safeContains, param);
                filter = filter.Or(lambda);
            }

            return filter;
        }
    }
}
