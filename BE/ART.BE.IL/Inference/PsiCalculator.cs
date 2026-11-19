using System.Text.Json;

namespace ART.BE.IL.Inference
{
    /// <summary>
    /// Chỉ số ổn định quần thể (PSI) của phân phối mã khái niệm so với phân phối tham chiếu (tập huấn luyện).
    /// Phân phối tham chiếu đọc từ file JSON do biến PSI_REFERENCE_PATH trỏ tới, dạng { "mã khái niệm": số lần xuất hiện, ... }.
    /// Chưa có file thì không tính (PSI = null).
    /// </summary>
    public static class PsiCalculator
    {
        private const double Epsilon = 1e-6;

        /// <summary>PSI = Σ (a_i − e_i) · ln(a_i / e_i) trên hợp các mã; a = tỉ lệ hiện tại, e = tỉ lệ tham chiếu (làm mịn bằng epsilon).</summary>
        public static double? Compute(IReadOnlyDictionary<int, long> current, IReadOnlyDictionary<int, double>? reference)
        {
            if (reference == null || reference.Count == 0) return null;
            double curTotal = current.Values.Sum();
            double refTotal = reference.Values.Sum();
            if (curTotal <= 0 || refTotal <= 0) return null;

            var psi = 0.0;
            foreach (var id in current.Keys.Union(reference.Keys))
            {
                var a = Math.Max(current.TryGetValue(id, out var c) ? c / curTotal : 0, Epsilon);
                var e = Math.Max(reference.TryGetValue(id, out var r) ? r / refTotal : 0, Epsilon);
                psi += (a - e) * Math.Log(a / e);
            }
            return psi;
        }

        /// <summary>Đọc phân phối tham chiếu từ file JSON. Trả null nếu chưa cấu hình hoặc file không đọc được.</summary>
        public static Dictionary<int, double>? LoadReference(string? path)
        {
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) return null;
            try
            {
                var raw = JsonSerializer.Deserialize<Dictionary<string, double>>(File.ReadAllText(path));
                if (raw == null) return null;
                var map = new Dictionary<int, double>();
                foreach (var (k, v) in raw)
                    if (int.TryParse(k, out var id) && v >= 0) map[id] = v;
                return map.Count > 0 ? map : null;
            }
            catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
            {
                return null;
            }
        }
    }
}
