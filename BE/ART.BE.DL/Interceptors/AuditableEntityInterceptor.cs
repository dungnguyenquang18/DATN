using ART.BE.Shared.Base;
using ART.BE.Shared.Utils;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace ART.BE.DL.Interceptors
{
    public class AuditableEntityInterceptor : SaveChangesInterceptor
    {
        private readonly IHttpContextAccessor _contextAccessor;

        public AuditableEntityInterceptor(IHttpContextAccessor contextAccessor)
        {
            _contextAccessor = contextAccessor;
        }

        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            UpdateAuditableEntities(eventData.Context);
            return base.SavingChangesAsync(eventData, result, cancellationToken);
        }

        private void UpdateAuditableEntities(DbContext? context)
        {
            if (context == null) return;

            string? userName = null;
            var current = DateTime.UtcNow;
            if (_contextAccessor.HttpContext?.User?.Identity?.IsAuthenticated == true)
            {
                userName = ClaimUtil.GetUserName(_contextAccessor.HttpContext.User);
            }

            foreach (var entry in context.ChangeTracker.Entries<BaseEntity>())
            {
                if (entry.State is EntityState.Added or EntityState.Modified)
                {
                    if (entry.State is EntityState.Added)
                    {
                        entry.Entity.CreatedBy = userName ?? "system";
                        entry.Entity.CreatedAt = current;
                    }
                    entry.Entity.LastModifiedBy = userName ?? "system";
                    entry.Entity.LastModifiedAt = current;
                }
            }
        }
    }
}