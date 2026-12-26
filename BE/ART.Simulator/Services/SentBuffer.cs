using System.Collections.Concurrent;
using ART.Simulator.Models;

namespace ART.Simulator.Services
{
    /// <summary>
    /// Giữ trong bộ nhớ các sự kiện log đã gửi thành công của từng thiết bị (vòng đệm Capacity phần tử mới nhất)
    /// để trang Thiết bị hiển thị nội dung đã gửi và xem trực tiếp. Không lưu xuống đĩa; mất khi khởi động lại.
    /// </summary>
    public sealed class SentBuffer
    {
        public const int Capacity = 1000;

        public readonly record struct Item(long Seq, DateTime TsUtc, string Text);

        /// <param name="LastSeq">Số thứ tự của sự kiện mới nhất (0 nếu chưa có), dùng làm mốc "after" cho lần lấy tiếp theo</param>
        /// <param name="LastBatchUtc">Thời điểm gửi lô gần nhất</param>
        /// <param name="LastBatchCount">Số sự kiện của lô gần nhất</param>
        public sealed record Snapshot(long LastSeq, DateTime? LastBatchUtc, int LastBatchCount, List<Item> Items);

        private sealed class Ring
        {
            public readonly object Lock = new();
            public long Seq;
            public DateTime? LastBatchUtc;
            public int LastBatchCount;
            public readonly LinkedList<Item> Items = new();
        }

        private readonly ConcurrentDictionary<string, Ring> _rings = new();

        public void Record(string deviceId, IReadOnlyList<SimEvent> events)
        {
            if (events.Count == 0) return;
            var ring = _rings.GetOrAdd(deviceId, _ => new Ring());
            lock (ring.Lock)
            {
                foreach (var e in events)
                {
                    ring.Items.AddLast(new Item(++ring.Seq, e.Ts, e.Text));
                    if (ring.Items.Count > Capacity) ring.Items.RemoveFirst();
                }
                ring.LastBatchUtc = DateTime.UtcNow;
                ring.LastBatchCount = events.Count;
            }
        }

        /// <summary>Sự kiện có Seq &gt; after, tối đa limit phần tử mới nhất, xếp theo thứ tự gửi (cũ trước).</summary>
        public Snapshot Get(string deviceId, long after = 0, int limit = 200)
        {
            if (!_rings.TryGetValue(deviceId, out var ring)) return new Snapshot(0, null, 0, new List<Item>());
            limit = Math.Clamp(limit, 1, Capacity);
            lock (ring.Lock)
            {
                var items = new List<Item>(Math.Min(limit, ring.Items.Count));
                for (var n = ring.Items.Last; n != null && n.Value.Seq > after && items.Count < limit; n = n.Previous)
                    items.Add(n.Value);
                items.Reverse();
                return new Snapshot(ring.Seq, ring.LastBatchUtc, ring.LastBatchCount, items);
            }
        }

        public void Clear(string deviceId) => _rings.TryRemove(deviceId, out _);
    }
}
