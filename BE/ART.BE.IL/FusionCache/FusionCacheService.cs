using ART.BE.BL.SystemContext.Services;
using ZiggyCreatures.Caching.Fusion;

namespace ART.BE.IL.FusionCache
{
    public class FusionCacheService : ICacheService
    {
        private readonly IFusionCache _cache;

        public FusionCacheService(IFusionCache cache)
        {
            _cache = cache;
        }

        public async Task<(bool exists, T? value)> GetAsync<T>(string key, CancellationToken cancellationToken = default)
        {
            var value = await _cache.TryGetAsync<T>(key, token: cancellationToken);
            if (value.HasValue)
            {
                return (true, value);
            }
            return (false, default);
        }

        public async Task<T> GetOrSetAsync<T>(string key, Func<CancellationToken, Task<T>> factory, TimeSpan duration, CancellationToken cancellationToken = default)
        {
            return await _cache.GetOrSetAsync(
                key,
                async ct => await factory(ct),
                duration,
                cancellationToken
            );
        }

        public async Task<bool> IsExistAsync<T>(string key, CancellationToken cancellationToken = default)
        {
            var (exists, _) = await GetAsync<T>(key, cancellationToken);
            return exists;
        }

        public void Remove(string key)
        {
            _cache.Remove(key);
        }

        public async Task RemoveAsync(string key, CancellationToken cancellationToken = default)
        {
            await _cache.RemoveAsync(key, token: cancellationToken);
        }

        public async Task SetAsync<T>(string key, T value, TimeSpan duration, CancellationToken cancellationToken = default)
        {
            await _cache.SetAsync<T>(key, value, duration, cancellationToken);
        }
    }
}
