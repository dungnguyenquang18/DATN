using System.Text.Json.Serialization;

namespace ART.Simulator.Models
{
    /// <summary>Cấu hình simulator, lưu ở data/config.json.</summary>
    public class SimConfig
    {
        public string BackendUrl { get; set; } = "http://localhost:5125";
        /// <summary>Tài khoản admin của BE, chỉ dùng để tạo thiết bị và cấp khóa API (dev).</summary>
        public string AdminAccount { get; set; } = "";
        public string AdminPassword { get; set; } = "";
        /// <summary>File dữ liệu phát lại do tools/pkl/export_sim.py tạo ra.</summary>
        public string DataFile { get; set; } = "data/sim-2025-12-21.json.gz";
        /// <summary>Chu kỳ gửi log lên BE (giây). Nhỏ hơn = đều hơn; log vẫn rải đều trong đoạn 5 phút.</summary>
        public int SendIntervalSeconds { get; set; } = 10;
        /// <summary>Đang phát hay tạm dừng (toàn bộ).</summary>
        public bool Running { get; set; }
    }

    /// <summary>Một thiết bị demo. Lưu ở data/devices.json.</summary>
    public class SimDevice
    {
        public string Id { get; set; } = "";          // GUID thiết bị ở BE
        public int Ext { get; set; }                   // mã thiết bị nguồn (chỉ số trong dev_vocab)
        public string Ip { get; set; } = "";
        public string Hostname { get; set; } = "";
        public string ApiKey { get; set; } = "";
        public bool Enabled { get; set; } = true;
        /// <summary>Đoạn dữ liệu tiếp theo sẽ phát (chỉ số trong danh sách đoạn của thiết bị).</summary>
        public int Cursor { get; set; }
        public long Sent { get; set; }
        public long Failed { get; set; }
        public DateTime? LastSentUtc { get; set; }
        public string? LastStatus { get; set; }
    }

    // ---- dữ liệu phát lại (JSON nén do export_sim.py tạo) ----
    public class SimData
    {
        [JsonPropertyName("source")] public string Source { get; set; } = "";
        [JsonPropertyName("devices")] public List<SimDataDevice> Devices { get; set; } = new();
    }

    public class SimDataDevice
    {
        [JsonPropertyName("ext")] public int Ext { get; set; }
        [JsonPropertyName("ip")] public string Ip { get; set; } = "";
        [JsonPropertyName("chunks")] public List<SimChunk> Chunks { get; set; } = new();

        /// <summary>Chỉ số đoạn có nhãn sự cố đầu tiên, -1 nếu không có.</summary>
        [JsonIgnore] public int FirstIncident => Chunks.FindIndex(c => c.Y == 1);
        [JsonIgnore] public int IncidentChunks => Chunks.Count(c => c.Y == 1);
    }

    public class SimChunk
    {
        [JsonPropertyName("t")] public string T { get; set; } = "";
        [JsonPropertyName("c")] public int[] C { get; set; } = Array.Empty<int>();
        [JsonPropertyName("y")] public int Y { get; set; }
    }
}
