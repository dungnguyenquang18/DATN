using System.Text.Json.Serialization;

namespace ART.Simulator.Models
{
    /// <summary>Chế độ gửi log, mỗi chế độ là một tab với file dữ liệu và danh sách thiết bị riêng.</summary>
    public static class SimModes
    {
        /// <summary>Mã khái niệm, POST /api/ingest/logs: cho mô hình học trên dữ liệu FPT (ART, Hồi quy logistic)</summary>
        public const string Concept = "concept";
        /// <summary>Log thô, POST /api/ingest/raw: cho mô hình có kèm từ điển (ví dụ BGL)</summary>
        public const string Raw = "raw";

        public static readonly (string Key, string Name, string Models)[] All =
        [
            (Concept, "Mã khái niệm (FPT)", "ART, Hồi quy logistic FPT"),
            (Raw, "Log thô (BGL)", "Hồi quy logistic BGL")
        ];

        public static string Normalize(string? mode) => mode == Raw ? Raw : Concept;
    }

    /// <summary>Một sự kiện sẽ gửi: mã khái niệm, hoặc dòng log thô khi Message khác null.</summary>
    public readonly record struct SimEvent(DateTime Ts, int Concept, string? Message = null, int? Severity = null)
    {
        public string Text => Message ?? Concept.ToString();
    }

    /// <summary>Cấu hình simulator, lưu ở data/config.json.</summary>
    public class SimConfig
    {
        public string BackendUrl { get; set; } = "http://localhost:5125";
        /// <summary>Tài khoản admin của BE, chỉ dùng để tạo thiết bị và cấp khóa API (dev).</summary>
        public string AdminAccount { get; set; } = "";
        public string AdminPassword { get; set; } = "";
        /// <summary>Chế độ đang phát; chỉ thiết bị của chế độ này được gửi log.</summary>
        public string Mode { get; set; } = SimModes.Concept;
        /// <summary>File dữ liệu phát lại của chế độ mã khái niệm, do tools/pkl/export_sim.py tạo ra.</summary>
        public string DataFile { get; set; } = "data/sim-2025-12-21.json.gz";
        /// <summary>File dữ liệu phát lại của chế độ log thô, do deploy-art-ai/tools/export_sim_raw.py tạo ra.</summary>
        public string RawDataFile { get; set; } = "data/sim-bgl.json.gz";
        /// <summary>Chu kỳ gửi log lên BE (giây). Nhỏ hơn = đều hơn; log vẫn rải đều trong đoạn 5 phút.</summary>
        public int SendIntervalSeconds { get; set; } = 10;
        /// <summary>Đang phát hay tạm dừng (toàn bộ).</summary>
        public bool Running { get; set; }
    }

    /// <summary>Một thiết bị demo. Lưu ở data/devices.json.</summary>
    public class SimDevice
    {
        /// <summary>Chế độ gửi của thiết bị; devices.json cũ chưa có trường này là mã khái niệm.</summary>
        public string Mode { get; set; } = SimModes.Concept;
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
        /// <summary>Dòng log thô (chế độ log thô), khi đó C rỗng</summary>
        [JsonPropertyName("m")] public SimRawLog[] M { get; set; } = Array.Empty<SimRawLog>();
        [JsonPropertyName("y")] public int Y { get; set; }

        [JsonIgnore] public int Count => M.Length > 0 ? M.Length : C.Length;
        public SimEvent EventAt(int i, DateTime ts) => M.Length > 0 ? new SimEvent(ts, 0, M[i].T, M[i].S) : new SimEvent(ts, C[i]);
    }

    public class SimRawLog
    {
        /// <summary>Mức syslog 0-7, null nếu không biết</summary>
        [JsonPropertyName("s")] public int? S { get; set; }
        [JsonPropertyName("t")] public string T { get; set; } = "";
    }
}
