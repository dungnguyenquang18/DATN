using System.Threading;

namespace ART.BE.BL.SystemContext.Services
{
    public interface ICacheService
    {
        Task SetAsync<T>(string key, T value, TimeSpan duration, CancellationToken cancellationToken = default);
        Task<(bool exists, T? value)> GetAsync<T>(string key, CancellationToken cancellationToken = default);
        Task<bool> IsExistAsync<T>(string key, CancellationToken cancellationToken = default);

        Task<T> GetOrSetAsync<T>(
            string key,
            Func<CancellationToken, Task<T>> factory,
            TimeSpan duration,
            CancellationToken cancellationToken = default);

        Task RemoveAsync(string key, CancellationToken cancellationToken = default);
        void Remove(string key);
    }
}
