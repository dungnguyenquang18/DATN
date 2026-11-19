using ART.BE.BL.SystemContext.Entities;
using ART.BE.BL.SystemContext.Services;
using ART.BE.BL.SystemContext.Utils;
using ART.BE.Shared.Base;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace ART.BE.DL.Interceptors
{
    public class CacheInvalidationInterceptor(
        ICacheService cacheService) : SaveChangesInterceptor
    {

        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            InvalidateCache(eventData.Context);
            var res = await base.SavingChangesAsync(eventData, result, cancellationToken);
            return res;
        }

        public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
        {
            var res = base.SavingChanges(eventData, result);
            InvalidateCache(eventData.Context);
            return res;
        }

        private void InvalidateCache(DbContext context)
        {
            var modifiedEntityTypes = context.ChangeTracker.Entries<BaseEntity>()
                .Where(e => e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
                .Select(e => e.Metadata.ClrType)
                .Distinct()
                .ToHashSet();

            if (modifiedEntityTypes.Contains(typeof(Setting)))
            {
                cacheService.Remove(SettingUtil.SETTING_CACHE_KEY);
            }

        }
    }
}
