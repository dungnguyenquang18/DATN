using System.IO.Compression;
using System.Text.Json;
using ART.Simulator.Models;

namespace ART.Simulator.Services
{
    /// <summary>
    /// Trạng thái dùng chung: cấu hình, danh sách thiết bị demo (lưu file JSON) và dữ liệu phát lại (nạp vào bộ nhớ).
    /// Mọi thay đổi đi qua lock để controller và worker không giẫm nhau.
    /// </summary>
    public sealed class SimStore
    {
        private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };
        private readonly object _lock = new();
        private readonly string _dir;
        private readonly Dictionary<string, (string Path, SimData Data)> _data = new(); // theo chế độ
        private DateTime _lastSave = DateTime.MinValue;

        public SimConfig Config { get; private set; } = new();
        public List<SimDevice> Devices { get; private set; } = new();
        public object Lock => _lock;

        public SimStore(IHostEnvironment env)
        {
            _dir = Path.Combine(env.ContentRootPath, "data");
            Directory.CreateDirectory(_dir);
            Config = Read<SimConfig>("config.json") ?? DefaultConfig();
            Devices = Read<List<SimDevice>>("devices.json") ?? new List<SimDevice>();
        }

        /// <summary>Lần chạy đầu (chưa có config.json): lấy mặc định từ SIM_BACKEND_URL, SIM_ADMIN_ACCOUNT, SIM_ADMIN_PASSWORD (dùng khi chạy trong docker).</summary>
        private static SimConfig DefaultConfig()
        {
            var c = new SimConfig();
            var url = Environment.GetEnvironmentVariable("SIM_BACKEND_URL");
            if (!string.IsNullOrWhiteSpace(url)) c.BackendUrl = url;
            c.AdminAccount = Environment.GetEnvironmentVariable("SIM_ADMIN_ACCOUNT") ?? "";
            c.AdminPassword = Environment.GetEnvironmentVariable("SIM_ADMIN_PASSWORD") ?? "";
            return c;
        }

        private T? Read<T>(string name)
        {
            var p = Path.Combine(_dir, name);
            if (!File.Exists(p)) return default;
            try { return JsonSerializer.Deserialize<T>(File.ReadAllText(p)); } catch { return default; }
        }

        public void SaveConfig() { lock (_lock) File.WriteAllText(Path.Combine(_dir, "config.json"), JsonSerializer.Serialize(Config, Json)); }

        /// <summary>Lưu danh sách thiết bị; force=false thì chỉ lưu tối đa mỗi 5 giây (con trỏ/bộ đếm đổi liên tục).</summary>
        public void SaveDevices(bool force = true)
        {
            lock (_lock)
            {
                if (!force && DateTime.UtcNow - _lastSave < TimeSpan.FromSeconds(5)) return;
                _lastSave = DateTime.UtcNow;
                File.WriteAllText(Path.Combine(_dir, "devices.json"), JsonSerializer.Serialize(Devices, Json));
            }
        }

        /// <summary>Dữ liệu phát lại của chế độ đang chọn; nạp lại khi đổi tên file. Null nếu file chưa có.</summary>
        public SimData? GetData(out string? error)
        {
            error = null;
            lock (_lock)
            {
                var mode = SimModes.Normalize(Config.Mode);
                var file = mode == SimModes.Raw ? Config.RawDataFile : Config.DataFile;
                var path = Path.IsPathRooted(file) ? file : Path.Combine(Path.GetDirectoryName(_dir)!, file);
                if (_data.TryGetValue(mode, out var cached) && cached.Path == path) return cached.Data;
                if (!File.Exists(path)) { error = $"Không thấy file dữ liệu: {path}"; return null; }
                try
                {
                    using var gz = new GZipStream(File.OpenRead(path), CompressionMode.Decompress);
                    var data = JsonSerializer.Deserialize<SimData>(gz) ?? new SimData();
                    _data[mode] = (path, data);
                    return data;
                }
                catch (Exception ex) { error = "Không đọc được file dữ liệu: " + ex.Message; return null; }
            }
        }
    }
}
