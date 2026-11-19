using ART.BE.BL.JobContext.DTOs;
using ART.BE.BL.JobContext.Services;
using StackExchange.Redis;
using System.Text.Json;

namespace ART.BE.IL.BackgroundJob
{
    public class RedisHostMetricsStore(IConnectionMultiplexer redis) : IHostMetricsStore
    {
        private const string HostsKey = "job:metrics:hosts";
        private static readonly TimeSpan Ttl = TimeSpan.FromSeconds(30);
        private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
        private static string Key(string host) => $"job:metrics:host:{host}";

        public async Task PublishAsync(string host, HostMetricsDto metrics)
        {
            var db = redis.GetDatabase();
            await db.StringSetAsync(Key(host), JsonSerializer.Serialize(metrics, Json), Ttl);
            await db.SetAddAsync(HostsKey, host);
        }

        public async Task<Dictionary<string, HostMetricsDto>> GetAllAsync()
        {
            var db = redis.GetDatabase();
            var result = new Dictionary<string, HostMetricsDto>();
            foreach (var member in await db.SetMembersAsync(HostsKey))
            {
                var host = member.ToString();
                var value = await db.StringGetAsync(Key(host));
                if (value.IsNullOrEmpty)
                {
                    await db.SetRemoveAsync(HostsKey, host);      // runner đã chết, số liệu hết hạn
                    continue;
                }
                try
                {
                    var dto = JsonSerializer.Deserialize<HostMetricsDto>(value.ToString(), Json);
                    if (dto != null) result[host] = dto;
                }
                catch (JsonException) { }
            }
            return result;
        }
    }
}
