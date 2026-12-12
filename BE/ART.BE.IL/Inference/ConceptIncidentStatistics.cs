using System.Text.Json;

namespace ART.BE.IL.Inference
{
    /// <summary>
    /// Thống kê thật P(Sự cố | mã khái niệm) tính từ dữ liệu có nhãn bằng tools/pkl/export_concept_stats.py.
    /// Chỉ dùng làm phương án dự phòng khi AI server không có /rootcause (không có ATE từ mô hình).
    /// Mã không có trong thống kê thì không có điểm (không bịa số).
    /// </summary>
    public static class ConceptIncidentStatistics
    {
        private const string DefaultFile = "concept_stats.json";
        private static readonly Lazy<Dictionary<int, double>> _probabilities = new(Load);

        /// <summary>Số mã có thống kê (0 = không nạp được file)</summary>
        public static int Count => _probabilities.Value.Count;

        public static bool TryGet(int conceptId, out double probability)
            => _probabilities.Value.TryGetValue(conceptId, out probability);

        private static Dictionary<int, double> Load()
        {
            var path = Environment.GetEnvironmentVariable("RCA_STATISTICS_PATH")
                       ?? Environment.GetEnvironmentVariable("CONCEPT_STATISTICS_PATH");
            if (string.IsNullOrWhiteSpace(path)) path = Path.Combine(AppContext.BaseDirectory, DefaultFile);
            if (!File.Exists(path)) return new();

            try
            {
                var loaded = JsonSerializer.Deserialize<Dictionary<string, double>>(File.ReadAllText(path));
                var dict = new Dictionary<int, double>();
                if (loaded != null)
                    foreach (var (k, v) in loaded)
                        if (int.TryParse(k, out var id)) dict[id] = Math.Clamp(v, 0.0, 1.0);
                return dict;
            }
            catch
            {
                return new();
            }
        }
    }
}
