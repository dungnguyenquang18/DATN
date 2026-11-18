using ART.BE.BL.DeviceContext.Entities;
using ART.BE.Shared.Requests;
using LinqKit;
using System.Linq.Expressions;

namespace ART.BE.BL.DeviceContext.Requests
{
    public class DeviceSearchRequest : PagingRequest<Device>
    {
        /// <summary>null: tất cả; true/false: chỉ thiết bị đang/không giám sát</summary>
        public bool? IsMonitored { get; set; }

        public override Expression<Func<Device, bool>> GetFilter()
        {
            var filter = PredicateBuilder.New<Device>(true);
            if (!string.IsNullOrWhiteSpace(Search))
                filter = filter.And(d => d.Ip.Contains(Search) || d.Hostname.Contains(Search));
            if (IsMonitored.HasValue)
                filter = filter.And(d => d.IsMonitored == IsMonitored.Value);
            return filter;
        }
    }
}
