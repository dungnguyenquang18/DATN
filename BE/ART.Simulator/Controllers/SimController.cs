using ART.Simulator.Models;
using ART.Simulator.Services;
using Microsoft.AspNetCore.Mvc;

namespace ART.Simulator.Controllers
{
    public class SimController(SimStore store, BackendClient backend, SimulatorWorker worker, SentBuffer sent) : Controller
    {
        public class IndexVm
        {
            /// <summary>Nội dung đã gửi gần nhất của từng thiết bị (khóa = Id thiết bị)</summary>
            public Dictionary<string, SentBuffer.Snapshot> Sent { get; set; } = new();
            public SimConfig Config { get; set; } = new();
            public List<SimDevice> Devices { get; set; } = new();
            public SimData? Data { get; set; }
            public string? DataError { get; set; }
            public string Health { get; set; } = "";
        }

        public async Task<IActionResult> Index(CancellationToken ct)
        {
            var vm = new IndexVm { Config = store.Config, Health = await backend.HealthAsync(ct) };
            lock (store.Lock) vm.Devices = store.Devices.Where(d => d.Mode == store.Config.Mode).ToList();
            foreach (var d in vm.Devices) vm.Sent[d.Id] = sent.Get(d.Id, 0, 100);
            vm.Data = store.GetData(out var err);
            vm.DataError = err;
            ViewBag.Message = TempData["msg"];
            return View(vm);
        }

        /// <summary>Nội dung đã gửi của một thiết bị (JSON), dùng cho nút "Xem trực tiếp". after = Seq cuối cùng client đã có.</summary>
        [HttpGet]
        public IActionResult Sent(string id, long after = 0, int limit = 200)
        {
            var s = sent.Get(id, after, limit);
            return Json(new
            {
                lastSeq = s.LastSeq,
                lastBatchUtc = s.LastBatchUtc,
                lastBatchCount = s.LastBatchCount,
                items = s.Items.Select(i => new { seq = i.Seq, ts = i.TsUtc.ToString("O"), c = i.Text })
            });
        }

        [HttpPost]
        public IActionResult Toggle()
        {
            store.Config.Running = !store.Config.Running;
            store.SaveConfig();
            return RedirectToAction(nameof(Index));
        }

        /// <summary>Chuyển tab: từ lúc này chỉ gửi log của chế độ được chọn, thiết bị chế độ kia tạm nghỉ.</summary>
        [HttpPost]
        public IActionResult Mode(string mode)
        {
            lock (store.Lock)
            {
                store.Config.Mode = SimModes.Normalize(mode);
                worker.ResetAll();
            }
            store.SaveConfig();
            return RedirectToAction(nameof(Index));
        }

        /// <summary>Thao tác trên một thiết bị: enable | disable | incident (nhảy tới đoạn sự cố) | reset (về đầu) | remove.</summary>
        [HttpPost]
        public IActionResult DeviceAction(string id, string act)
        {
            var data = store.GetData(out _);
            lock (store.Lock)
            {
                var dev = store.Devices.FirstOrDefault(d => d.Id == id);
                if (dev == null) { TempData["msg"] = "Không thấy thiết bị"; return RedirectToAction(nameof(Index)); }
                switch (act)
                {
                    case "enable": dev.Enabled = true; break;
                    case "disable": dev.Enabled = false; break;
                    case "reset": dev.Cursor = 0; worker.ResetDevice(id); break;
                    case "incident":
                        var src = data?.Devices.FirstOrDefault(d => d.Ext == dev.Ext);
                        var first = src?.FirstIncident ?? -1;
                        if (first < 0) { TempData["msg"] = $"{dev.Ip} không có đoạn sự cố trong file dữ liệu"; break; }
                        dev.Cursor = Math.Max(0, first - 3); // vài đoạn bình thường trước khi vào sự cố
                        worker.ResetDevice(id);
                        TempData["msg"] = $"{dev.Ip}: sẽ phát từ đoạn {dev.Cursor}, sự cố bắt đầu ở đoạn {first}";
                        break;
                    case "remove": store.Devices.Remove(dev); worker.ResetDevice(id); sent.Clear(id); break;
                }
            }
            store.SaveDevices();
            return RedirectToAction(nameof(Index));
        }

        public IActionResult Add()
        {
            var data = store.GetData(out var err);
            ViewBag.Error = err;
            ViewBag.Existing = store.Devices.Select(d => d.Ext).ToHashSet();
            return View(data);
        }

        /// <summary>Thêm thiết bị: ext là các mã đã tích chọn; first&gt;0 thì lấy N thiết bị đầu tiên chưa thêm (ưu tiên thiết bị có sự cố).</summary>
        [HttpPost]
        public async Task<IActionResult> Add(int[] ext, int first, CancellationToken ct)
        {
            string mode;
            SimData? data;
            string? err;
            lock (store.Lock) { mode = store.Config.Mode; data = store.GetData(out err); }
            if (data == null) { TempData["msg"] = err; return RedirectToAction(nameof(Index)); }

            var existing = store.Devices.Select(d => d.Ext).ToHashSet();
            var pick = ext.ToList();
            if (first > 0)
                pick.AddRange(data.Devices.Where(d => !existing.Contains(d.Ext) && !pick.Contains(d.Ext))
                    .OrderByDescending(d => d.IncidentChunks).Take(first).Select(d => d.Ext));

            var results = new List<string>();
            foreach (var e in pick.Distinct().Where(e => !existing.Contains(e)))
            {
                var src = data.Devices.First(d => d.Ext == e);
                try
                {
                    var (id, key) = await backend.ProvisionAsync(src.Ext, src.Ip, "sim-" + src.Ip, ct);
                    lock (store.Lock) store.Devices.Add(new SimDevice { Mode = mode, Id = id, Ext = src.Ext, Ip = src.Ip, Hostname = "sim-" + src.Ip, ApiKey = key });
                    store.SaveDevices();
                    results.Add($"{src.Ip}: OK");
                }
                catch (Exception ex) { results.Add($"{src.Ip}: LỖI {ex.Message}"); }
            }
            TempData["msg"] = results.Count == 0 ? "Không có thiết bị mới để thêm" : string.Join(" | ", results);
            return RedirectToAction(nameof(Index));
        }

        public IActionResult Settings() => View(store.Config);

        [HttpPost]
        public IActionResult Settings(string backendUrl, string adminAccount, string? adminPassword, string dataFile, string rawDataFile, int sendIntervalSeconds)
        {
            var c = store.Config;
            c.BackendUrl = backendUrl.Trim();
            c.AdminAccount = adminAccount.Trim();
            if (!string.IsNullOrEmpty(adminPassword)) c.AdminPassword = adminPassword;
            c.DataFile = dataFile.Trim();
            c.RawDataFile = rawDataFile.Trim();
            c.SendIntervalSeconds = Math.Clamp(sendIntervalSeconds, 1, 300);
            store.SaveConfig();
            TempData["msg"] = "Đã lưu cấu hình";
            return RedirectToAction(nameof(Index));
        }
    }
}
