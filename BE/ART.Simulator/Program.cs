using ART.Simulator.Services;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddControllersWithViews();
// khóa mã hóa cookie lưu trong data/keys (thư mục được mount ở docker) để khởi động lại không bị đăng xuất
builder.Services.AddDataProtection()
    .SetApplicationName("ART.Simulator")
    .PersistKeysToFileSystem(new DirectoryInfo(Path.Combine(builder.Environment.ContentRootPath, "data", "keys")));
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(o =>
    {
        o.LoginPath = "/account/login";
        o.Cookie.Name = "art_sim_auth";
        o.Cookie.HttpOnly = true;
        o.Cookie.SameSite = SameSiteMode.Lax;
        o.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest; // sau nginx https vẫn là http nội bộ nên không ép Always
        o.ExpireTimeSpan = TimeSpan.FromHours(8);
        o.SlidingExpiration = true;
    });
// mặc định mọi trang đều phải đăng nhập; chỉ /account/login và /healthz được mở
builder.Services.AddAuthorization(o => o.FallbackPolicy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());
builder.Services.AddSingleton<SimStore>();
builder.Services.AddSingleton<BackendClient>();
builder.Services.AddSingleton<SentBuffer>();
builder.Services.AddSingleton<SimulatorWorker>();
builder.Services.AddHostedService(sp => sp.GetRequiredService<SimulatorWorker>());

var app = builder.Build();
// kiểm tra sống nhẹ cho run.sh/CD: không gọi BE (trang chủ có gọi /api/health của BE nên có thể chậm)
app.MapGet("/healthz", () => Results.Text("ok")).AllowAnonymous();
app.UseStaticFiles();
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllerRoute("default", "{controller=Sim}/{action=Index}/{id?}");
app.Run();
