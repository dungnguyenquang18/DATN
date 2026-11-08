using ART.BE.BL.JobContext.Live;
using StackExchange.Redis;
using System.Text.Json;

namespace ART.BE.IL.BackgroundJob
{
    public class RedisRunLiveService(IConnectionMultiplexer redis) : IRunLiveService
    {
        private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
        private static readonly TimeSpan Ttl = TimeSpan.FromSeconds(RunLiveKeys.TtlSeconds);

        public async Task SetAsync(RunLiveState state)
        {
            var json = JsonSerializer.Serialize(state, Json);
            await redis.GetDatabase().StringSetAsync(RunLiveKeys.Key(state.RunId), json, Ttl);
            await redis.GetSubscriber().PublishAsync(RedisChannel.Literal(RunLiveKeys.LiveChannel), json);
        }

        public Task RemoveAsync(Guid runId) =>
            redis.GetDatabase().KeyDeleteAsync(RunLiveKeys.Key(runId));

        public async Task<Dictionary<Guid, RunLiveState>> GetManyAsync(IEnumerable<Guid> runIds)
        {
            var ids = runIds.Distinct().ToList();
            var result = new Dictionary<Guid, RunLiveState>();
            if (ids.Count == 0) return result;

            var values = await redis.GetDatabase()
                .StringGetAsync(ids.Select(i => (RedisKey)RunLiveKeys.Key(i)).ToArray());

            for (var i = 0; i < ids.Count; i++)
            {
                if (values[i].IsNullOrEmpty) continue;
                var state = JsonSerializer.Deserialize<RunLiveState>(values[i].ToString(), Json);
                if (state is not null) result[ids[i]] = state;
            }
            return result;
        }

        public Task PublishStatusAsync(RunStatusEvent ev) =>
            redis.GetSubscriber().PublishAsync(
                RedisChannel.Literal(RunLiveKeys.StatusChannel),
                JsonSerializer.Serialize(ev, Json));
    }
}