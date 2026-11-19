using StackExchange.Redis;

namespace ART.BE.IL.BackgroundJob
{
    /// <summary>
    /// Khóa leader trên Redis: nhiều instance cùng chạy một dịch vụ nền thì chỉ một instance làm việc.
    /// Gọi TryAcquireAsync mỗi vòng lặp: giữ được khóa thì gia hạn, chưa có thì thử lấy.
    /// Redis lỗi => coi như không phải leader (không ai làm việc, an toàn hơn là hai nơi cùng làm).
    /// </summary>
    public sealed class RedisLeaderLock(IConnectionMultiplexer redis, string key, TimeSpan ttl)
    {
        private readonly RedisValue _token = Guid.NewGuid().ToString("N");
        private bool _held;

        public bool IsLeader => _held;

        public async Task<bool> TryAcquireAsync()
        {
            try
            {
                var db = redis.GetDatabase();
                if (_held)
                {
                    _held = await db.LockExtendAsync(key, _token, ttl);
                    if (_held) return true;
                }
                _held = await db.LockTakeAsync(key, _token, ttl);
            }
            catch
            {
                _held = false;
            }
            return _held;
        }

        public async Task ReleaseAsync()
        {
            if (!_held) return;
            _held = false;
            try { await redis.GetDatabase().LockReleaseAsync(key, _token); }
            catch { /* hết TTL sẽ tự nhả */ }
        }
    }
}
