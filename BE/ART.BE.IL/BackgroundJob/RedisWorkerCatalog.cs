using ART.BE.BL.JobContext.DTOs;
using ART.BE.BL.JobContext.Services;
using StackExchange.Redis;
using System.Text.Json;

namespace ART.BE.IL.BackgroundJob
{
    /// <summary>
    /// Danh mục worker trên Redis: mỗi host một key "job:workers:host:{tên}" có hạn 30 giây (runner làm mới theo nhịp tim),
    /// cộng một SET "job:workers:hosts" làm mục lục để App không phải quét key.
    /// </summary>
    public class RedisWorkerCatalog(IConnectionMultiplexer redis) : IWorkerCatalog
    {
        private const string HostsKey = "job:workers:hosts";
        private static readonly TimeSpan Ttl = TimeSpan.FromSeconds(30);
        private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

        private static string HostKey(string host) => $"job:workers:host:{host}";

        public async Task PublishAsync(string host, IEnumerable<WorkerInfoDto> workers)
        {
            var db = redis.GetDatabase();
            await db.StringSetAsync(HostKey(host), JsonSerializer.Serialize(workers.ToList(), Json), Ttl);
            await db.SetAddAsync(HostsKey, host);
        }

        public async Task<List<WorkerInfoDto>> GetAsync()
        {
            var db = redis.GetDatabase();
            var byName = new Dictionary<string, WorkerInfoDto>();

            foreach (var member in await db.SetMembersAsync(HostsKey))
            {
                var host = member.ToString();
                var value = await db.StringGetAsync(HostKey(host));
                if (value.IsNullOrEmpty)
                {
                    await db.SetRemoveAsync(HostsKey, host);       // host đã hết hạn (runner chết)
                    continue;
                }

                List<WorkerInfoDto>? list;
                try { list = JsonSerializer.Deserialize<List<WorkerInfoDto>>(value.ToString(), Json); }
                catch (JsonException) { continue; }
                if (list is null) continue;

                foreach (var w in list)
                {
                    if (!byName.TryGetValue(w.Name, out var cur))
                    {
                        w.Hosts = [host];
                        w.Online = true;
                        byName[w.Name] = w;
                    }
                    else if (!cur.Hosts.Contains(host))
                    {
                        cur.Hosts.Add(host);
                    }
                }
            }

            return byName.Values.OrderBy(w => w.DisplayName).ThenBy(w => w.Name).ToList();
        }
    }
}
