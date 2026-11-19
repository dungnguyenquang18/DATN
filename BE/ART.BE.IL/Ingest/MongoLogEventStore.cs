using ART.BE.BL.DeviceContext.Services;
using MongoDB.Bson;
using MongoDB.Driver;

namespace ART.BE.IL.Ingest
{
    /// <summary>Cấu hình MongoDB đọc từ biến môi trường MONGO_CONNECTION, MONGO_DB, MONGO_EVENT_TTL_HOURS.</summary>
    public sealed class MongoOptions
    {
        public string Connection { get; init; } = string.Empty;
        public string Database { get; init; } = "art_logs";
        public int TtlHours { get; init; } = 24;

        public static MongoOptions FromEnvironment() => new()
        {
            Connection = Environment.GetEnvironmentVariable("MONGO_CONNECTION") ?? string.Empty,
            Database = Environment.GetEnvironmentVariable("MONGO_DB") is { Length: > 0 } db ? db : "art_logs",
            TtlHours = int.TryParse(Environment.GetEnvironmentVariable("MONGO_EVENT_TTL_HOURS"), out var h) && h > 0 ? h : 24,
        };
    }

    /// <summary>
    /// Collection "log_events": mỗi sự kiện một document {d: id thiết bị, t: thời điểm UTC, c: mã khái niệm}.
    /// Chỉ mục (d, t) cho truy vấn theo thiết bị và chỉ mục TTL trên t để tự xóa dữ liệu cũ.
    /// </summary>
    public sealed class MongoLogEventStore(MongoOptions opt) : ILogEventStore
    {
        private const string Collection = "log_events";
        private readonly SemaphoreSlim _init = new(1, 1);
        private IMongoCollection<BsonDocument>? _col;

        private readonly Lazy<MongoClient> _client = new(() => new MongoClient(opt.Connection), LazyThreadSafetyMode.PublicationOnly);

        public bool IsConfigured => !string.IsNullOrWhiteSpace(opt.Connection);

        private async Task<IMongoCollection<BsonDocument>> GetAsync(CancellationToken ct)
        {
            if (_col != null) return _col;
            if (!IsConfigured) throw new InvalidOperationException("Chưa cấu hình MONGO_CONNECTION");
            await _init.WaitAsync(ct);
            try
            {
                if (_col != null) return _col;
                var col = _client.Value.GetDatabase(opt.Database).GetCollection<BsonDocument>(Collection);
                await col.Indexes.CreateManyAsync(new[]
                {
                    new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("d").Ascending("t")),
                    new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("t"),
                        new CreateIndexOptions { ExpireAfter = TimeSpan.FromHours(opt.TtlHours) }),
                }, ct);
                _col = col;
                return col;
            }
            finally { _init.Release(); }
        }

        public async Task<int> AppendAsync(long deviceId, IReadOnlyList<LogEvent> events, CancellationToken ct = default)
        {
            if (events.Count == 0) return 0;
            var col = await GetAsync(ct);
            var docs = new List<BsonDocument>(events.Count);
            foreach (var e in events)
                docs.Add(new BsonDocument { { "d", deviceId }, { "t", DateTime.SpecifyKind(e.TsUtc, DateTimeKind.Utc) }, { "c", e.Concept } });
            // ordered=true: _id (ObjectId) tăng dần theo thứ tự gửi, dùng làm khóa phụ khi trùng thời điểm
            await col.InsertManyAsync(docs, new InsertManyOptions { IsOrdered = true }, ct);
            return docs.Count;
        }

        public async Task<IReadOnlyDictionary<long, int[]>> ReadWindowsAsync(DateTime startUtc, DateTime endUtc, CancellationToken ct = default)
        {
            var col = await GetAsync(ct);
            var f = Builders<BsonDocument>.Filter;
            var filter = f.Gt("t", DateTime.SpecifyKind(startUtc, DateTimeKind.Utc)) & f.Lte("t", DateTime.SpecifyKind(endUtc, DateTimeKind.Utc));
            var cursor = await col.Find(filter)
                .Sort(Builders<BsonDocument>.Sort.Ascending("t").Ascending("_id"))
                .Project(Builders<BsonDocument>.Projection.Include("d").Include("c").Exclude("_id"))
                .ToCursorAsync(ct);

            var map = new Dictionary<long, List<int>>();
            while (await cursor.MoveNextAsync(ct))
            {
                foreach (var d in cursor.Current)
                {
                    var id = d["d"].ToInt64();
                    if (!map.TryGetValue(id, out var list)) map[id] = list = new List<int>();
                    list.Add(d["c"].ToInt32());
                }
            }
            return map.ToDictionary(kv => kv.Key, kv => kv.Value.ToArray());
        }

        public async Task<IReadOnlyList<LogEvent>> ReadDeviceEventsAsync(long deviceId, DateTime fromUtc, DateTime toUtc, int limit, CancellationToken ct = default)
        {
            var col = await GetAsync(ct);
            var f = Builders<BsonDocument>.Filter;
            var filter = f.Eq("d", deviceId)
                & f.Gte("t", DateTime.SpecifyKind(fromUtc, DateTimeKind.Utc))
                & f.Lte("t", DateTime.SpecifyKind(toUtc, DateTimeKind.Utc));
            var docs = await col.Find(filter)
                .Sort(Builders<BsonDocument>.Sort.Descending("t").Descending("_id"))
                .Limit(limit)
                .Project(Builders<BsonDocument>.Projection.Include("t").Include("c").Exclude("_id"))
                .ToListAsync(ct);
            return docs.Select(d => new LogEvent(d["t"].ToUniversalTime(), d["c"].ToInt32())).ToList();
        }

        public async Task PingAsync(CancellationToken ct = default)
        {
            if (!IsConfigured) throw new InvalidOperationException("Chưa cấu hình MONGO_CONNECTION");
            var db = _client.Value.GetDatabase(opt.Database);
            await db.RunCommandAsync<BsonDocument>(new BsonDocument("ping", 1), cancellationToken: ct);
        }

        public async Task<IngestStatsDto> GetStatsAsync(CancellationToken ct = default)
        {
            var stats = new IngestStatsDto { Configured = IsConfigured };
            if (!IsConfigured) return stats;

            var col = await GetAsync(ct);
            var now = DateTime.UtcNow;
            var f = Builders<BsonDocument>.Filter;
            Task<long> CountSince(int minutes) => col.CountDocumentsAsync(f.Gt("t", now.AddMinutes(-minutes)), cancellationToken: ct);

            var total = col.EstimatedDocumentCountAsync(cancellationToken: ct);
            var m1 = CountSince(1); var m5 = CountSince(5); var m15 = CountSince(15);
            var latest = col.Find(FilterDefinition<BsonDocument>.Empty).Sort(Builders<BsonDocument>.Sort.Descending("t"))
                .Project(Builders<BsonDocument>.Projection.Include("t")).FirstOrDefaultAsync(ct);
            var perDevice = col.Aggregate()
                .Match(f.Gt("t", now.AddMinutes(-15)))
                .Group(new BsonDocument { { "_id", "$d" }, { "n", new BsonDocument("$sum", 1) }, { "last", new BsonDocument("$max", "$t") } })
                .ToListAsync(ct);
            await Task.WhenAll(total, m1, m5, m15, latest, perDevice);

            stats.Total = total.Result; stats.Last1Min = m1.Result; stats.Last5Min = m5.Result; stats.Last15Min = m15.Result;
            stats.LatestEventUtc = latest.Result?["t"].ToUniversalTime();
            stats.Devices = perDevice.Result
                .Select(d => new DeviceIngestDto { DeviceId = d["_id"].ToInt64(), Events15Min = d["n"].ToInt64(), LastEventUtc = d["last"].ToUniversalTime() })
                .OrderByDescending(d => d.LastEventUtc).ToList();
            return stats;
        }
    }
}
