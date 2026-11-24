using System.Collections.Concurrent;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ART.Simulator.Controllers
{
    /// <summary>Đăng nhập giao diện Simulator. Tài khoản lấy từ biến môi trường SIM_UI_USER / SIM_UI_PASSWORD (không lưu trong file).</summary>
    [AllowAnonymous]
    public class AccountController : Controller
    {
        private const int MaxFails = 5;
        private static readonly TimeSpan Window = TimeSpan.FromMinutes(10);
        // khóa = IP máy gọi; giá trị = (số lần sai, mốc sai đầu tiên). Chỉ trong bộ nhớ, đủ để chặn dò mật khẩu.
        private static readonly ConcurrentDictionary<string, (int Count, DateTime Since)> Fails = new();

        [HttpGet]
        public IActionResult Login(string? returnUrl) => View(model: returnUrl);

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Login(string? user, string? password, string? returnUrl)
        {
            var expectedUser = Environment.GetEnvironmentVariable("SIM_UI_USER") ?? "";
            var expectedPass = Environment.GetEnvironmentVariable("SIM_UI_PASSWORD") ?? "";
            ViewBag.ReturnUrl = returnUrl;

            if (expectedUser.Length == 0 || expectedPass.Length == 0)
                return Fail("Chưa cấu hình SIM_UI_USER / SIM_UI_PASSWORD nên không thể đăng nhập.", returnUrl);

            var key = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "?";
            if (Fails.TryGetValue(key, out var f) && DateTime.UtcNow - f.Since < Window && f.Count >= MaxFails)
                return Fail("Sai quá nhiều lần, thử lại sau ít phút.", returnUrl);

            var ok = Same(user ?? "", expectedUser) & Same(password ?? "", expectedPass);
            if (!ok)
            {
                Fails.AddOrUpdate(key, _ => (1, DateTime.UtcNow),
                    (_, old) => DateTime.UtcNow - old.Since >= Window ? (1, DateTime.UtcNow) : (old.Count + 1, old.Since));
                await Task.Delay(500);
                return Fail("Sai tài khoản hoặc mật khẩu.", returnUrl);
            }

            Fails.TryRemove(key, out _);
            var id = new ClaimsIdentity(new[] { new Claim(ClaimTypes.Name, expectedUser) }, CookieAuthenticationDefaults.AuthenticationScheme);
            await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, new ClaimsPrincipal(id),
                new AuthenticationProperties { IsPersistent = false });
            return LocalRedirect(!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl) ? returnUrl : "/");
        }

        [HttpPost, ValidateAntiForgeryToken, Authorize]
        public async Task<IActionResult> Logout()
        {
            await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return RedirectToAction(nameof(Login));
        }

        private IActionResult Fail(string message, string? returnUrl)
        {
            ViewBag.Error = message;
            return View(nameof(Login), returnUrl);
        }

        /// <summary>So sánh thời gian không đổi (băm trước để độ dài không lộ ra).</summary>
        private static bool Same(string a, string b) =>
            CryptographicOperations.FixedTimeEquals(SHA256.HashData(Encoding.UTF8.GetBytes(a)), SHA256.HashData(Encoding.UTF8.GetBytes(b)));
    }
}
