using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ART.Simulator.Models;

namespace ART.Simulator.Services
{
    /// <summary>Gọi BE: tạo thiết bị + cấp khóa (cần tài khoản admin) và gửi log bằng khóa API (không cần đăng nhập).</summary>
    public sealed class BackendClient(SimStore store)
    {
        private static readonly HttpClient Ingest = new() { Timeout = TimeSpan.FromSeconds(30) };

        public record IngestResult(bool Ok, HttpStatusCode Status, string Message);

        public async Task<IngestResult> SendAsync(SimDevice dev, IReadOnlyList<SimEvent> events, CancellationToken ct)
        {
            var raw = dev.Mode == SimModes.Raw;
            var req = new HttpRequestMessage(HttpMethod.Post, store.Config.BackendUrl.TrimEnd('/') + (raw ? "/api/ingest/raw" : "/api/ingest/logs"))
            {
                Content = raw
                    ? JsonContent.Create(new { events = events.Select(e => new { ts = e.Ts.ToString("O"), message = e.Message, severity = e.Severity }) })
                    : JsonContent.Create(new { events = events.Select(e => new { ts = e.Ts.ToString("O"), concept = e.Concept }) })
            };
            req.Headers.Add("X-Api-Key", dev.ApiKey);
            try
            {
                using var res = await Ingest.SendAsync(req, ct);
                var body = await res.Content.ReadAsStringAsync(ct);
                return new IngestResult(res.IsSuccessStatusCode, res.StatusCode, res.IsSuccessStatusCode ? body : $"HTTP {(int)res.StatusCode} {Trim(body)}");
            }
            catch (Exception ex) when (ex is not OperationCanceledException) { return new IngestResult(false, 0, ex.Message); }
        }

        /// <summary>Đăng nhập admin, bảo đảm thiết bị tồn tại ở BE (tạo nếu chưa có) rồi cấp một khóa API mới.</summary>
        public async Task<(string DeviceId, string Key)> ProvisionAsync(int ext, string ip, string hostname, CancellationToken ct)
        {
            var cfg = store.Config;
            if (string.IsNullOrWhiteSpace(cfg.AdminAccount)) throw new InvalidOperationException("Chưa cấu hình tài khoản admin của BE (trang Cấu hình)");
            var cookies = new CookieContainer();
            using var http = new HttpClient(new HttpClientHandler { CookieContainer = cookies }) { BaseAddress = new Uri(cfg.BackendUrl.TrimEnd('/') + "/"), Timeout = TimeSpan.FromSeconds(30) };

            using (var login = await http.PostAsJsonAsync("api/users/sign-in", new { account = cfg.AdminAccount, password = cfg.AdminPassword }, ct))
                if (!login.IsSuccessStatusCode) throw new InvalidOperationException($"Đăng nhập BE thất bại (HTTP {(int)login.StatusCode})");

            var id = await FindDeviceAsync(http, ip, ct);
            if (id == null)
            {
                using var create = await http.PostAsJsonAsync("api/devices", new { externalId = ext, ip, hostname }, ct);
                if (!create.IsSuccessStatusCode)
                    throw new InvalidOperationException($"Tạo thiết bị {ip} thất bại: HTTP {(int)create.StatusCode} {Trim(await create.Content.ReadAsStringAsync(ct))}");
                id = await FindDeviceAsync(http, ip, ct) ?? throw new InvalidOperationException("Tạo thiết bị xong nhưng không tìm thấy lại");
            }

            using var key = await http.PostAsJsonAsync($"api/devices/{id}/keys", new { name = "simulator" }, ct);
            if (!key.IsSuccessStatusCode) throw new InvalidOperationException($"Cấp khóa thất bại: HTTP {(int)key.StatusCode}");
            using var doc = JsonDocument.Parse(await key.Content.ReadAsStringAsync(ct));
            return (id, doc.RootElement.GetProperty("key").GetString()!);
        }

        private static async Task<string?> FindDeviceAsync(HttpClient http, string ip, CancellationToken ct)
        {
            using var res = await http.GetAsync($"api/devices?pageSize=10&search={Uri.EscapeDataString(ip)}", ct);
            if (!res.IsSuccessStatusCode) return null;
            using var doc = JsonDocument.Parse(await res.Content.ReadAsStringAsync(ct));
            foreach (var d in doc.RootElement.GetProperty("items").EnumerateArray())
                if (d.GetProperty("ip").GetString() == ip) return d.GetProperty("id").GetString();
            return null;
        }

        /// <summary>Thử gọi /api/health của BE để hiện trạng thái kết nối.</summary>
        public async Task<string> HealthAsync(CancellationToken ct)
        {
            try
            {
                using var res = await Ingest.GetAsync(store.Config.BackendUrl.TrimEnd('/') + "/api/health", ct);
                return $"HTTP {(int)res.StatusCode} {Trim(await res.Content.ReadAsStringAsync(ct))}";
            }
            catch (Exception ex) { return "Không kết nối được: " + ex.Message; }
        }

        private static string Trim(string s) => s.Length > 200 ? s[..200] + "…" : s;
    }
}
