using ART.BE.BL.IdentityContext.Entities;
using ART.BE.BL.IdentityContext.Enums;
using ART.BE.Shared.Requests;
using LinqKit;
using System.Linq.Expressions;

namespace ART.BE.BL.IdentityContext.Requests
{
    public class UserPagingRequest : PagingRequest<User>
    {
        public bool? IsLocked { get; set; }
        public string? Role { get; set; }

        public override Expression<Func<User, bool>> GetFilter()
        {
            var filter = base.GetFilter();

            if (IsLocked != null)
            {
                filter = filter.And(u => u.IsLocked == IsLocked);
            }

            if (Role != null)
            {
                filter = filter.And(u => u.Role.RoleName == Role);
            }

            return filter;
        }
    }
}
