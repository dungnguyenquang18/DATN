using ART.Simulator.Models;

namespace ART.Simulator.Services
{
    /// <summary>
    /// Phát lại dữ liệu như các thiết bị thật đang gửi log. Cứ mỗi mốc 5 phút (theo đồng hồ thật) mỗi thiết bị lấy đoạn dữ liệu kế tiếp,
    /// rải đều các sự kiện của đoạn đó trong 5 phút (ts nằm trong (mốc, mốc+5p]) và gửi dần lên BE mỗi SendIntervalSeconds giây.
    /// Nhờ vậy cửa sổ 15 phút do BE gom (3 đoạn liên tiếp) giống cửa sổ gốc của dataset.
    /// </summary>
    public sealed class SimulatorWorker(SimStore store, BackendClient backend, SentBuffer sent, ILogger<SimulatorWorker> log) : BackgroundService
    {
        private const int MaxBatch = 5000;
        private static readonly TimeSpan Slot = TimeSpan.FromMinutes(5);

        private sealed class Rt
        {
            public DateTime SlotStart;
            public DateTime NextSend;
            public readonly List<SimEvent> Pending = new();
        }

        private readonly System.Collections.Concurrent.ConcurrentDictionary<string, Rt> _rt = new();

        protected override async Task ExecuteAsync(CancellationToken stop)
        {
            while (!stop.IsCancellationRequested)
            {
                try { await TickAsync(stop); }
                catch (Exception ex) when (ex is not OperationCanceledException) { log.LogError(ex, "Lỗi vòng phát"); }
                try { await Task.Delay(1000, stop); } catch (OperationCanceledException) { }
            }
        }

        private async Task TickAsync(CancellationToken ct)
        {
            if (!store.Config.Running) return;
            SimData? data;
            List<SimDevice> devices;
            lock (store.Lock) // chế độ, dữ liệu và thiết bị phải cùng một thời điểm
            {
                data = store.GetData(out _);
                devices = store.Devices.Where(d => d.Enabled && d.Mode == store.Config.Mode).ToList();
            }
            if (data == null) return;

            var now = DateTime.UtcNow;
            var slotStart = new DateTime(now.Ticks - now.Ticks % Slot.Ticks, DateTimeKind.Utc);
            var interval = TimeSpan.FromSeconds(Math.Max(1, store.Config.SendIntervalSeconds));
            var changed = false;

            foreach (var dev in devices)
            {
                var rt = _rt.GetOrAdd(dev.Id, _ => new Rt());

                if (rt.SlotStart != slotStart)
                {
                    var src = data.Devices.FirstOrDefault(d => d.Ext == dev.Ext);
                    if (src == null || src.Chunks.Count == 0) { dev.LastStatus = "Không có dữ liệu cho thiết bị này trong file dữ liệu"; rt.SlotStart = slotStart; continue; }

                    if (dev.Cursor < 0 || dev.Cursor >= src.Chunks.Count) dev.Cursor = 0;
                    var chunk = src.Chunks[dev.Cursor];
                    for (var i = 0; i < chunk.Count; i++)
                        rt.Pending.Add(chunk.EventAt(i, slotStart + TimeSpan.FromTicks(Slot.Ticks * (i + 1) / chunk.Count)));
                    dev.Cursor = (dev.Cursor + 1) % src.Chunks.Count;
                    rt.SlotStart = slotStart;
                    changed = true;
                }

                // bỏ sự kiện quá cũ (BE từ chối > 2 giờ)
                rt.Pending.RemoveAll(e => now - e.Ts > TimeSpan.FromMinutes(100));

                if (now < rt.NextSend) continue;
                rt.NextSend = now + interval;

                var due = rt.Pending.Where(e => e.Ts <= now).Take(MaxBatch).ToList();
                if (due.Count == 0) continue;

                var res = await backend.SendAsync(dev, due, ct);
                if (res.Ok)
                {
                    sent.Record(dev.Id, due);
                    rt.Pending.RemoveRange(0, due.Count); // due là đoạn đầu của Pending (Pending sắp theo thời gian)
                    dev.Sent += due.Count;
                    dev.LastSentUtc = DateTime.UtcNow;
                    dev.LastStatus = "OK " + res.Message;
                }
                else
                {
                    dev.Failed++;
                    dev.LastStatus = res.Message;
                    // khóa bị thu hồi/sai: không thử lại liên tục
                    if (res.Status == System.Net.HttpStatusCode.Unauthorized) { dev.Enabled = false; dev.LastStatus = "Khóa API không hợp lệ hoặc đã bị thu hồi (đã tắt thiết bị)"; }
                }
                changed = true;
            }

            if (changed) store.SaveDevices(force: false);
        }

        /// <summary>Xóa hàng đợi của thiết bị (khi nhảy tới đoạn khác hoặc gỡ thiết bị).</summary>
        public void ResetDevice(string id) => _rt.TryRemove(id, out _);

        /// <summary>Xóa hàng đợi của mọi thiết bị (khi đổi chế độ, để không gửi bù log cũ lúc quay lại).</summary>
        public void ResetAll() => _rt.Clear();
    }
}
