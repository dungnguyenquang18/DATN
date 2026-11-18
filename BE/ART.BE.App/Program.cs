using DotNetEnv;
using ART.BE.App.Filters;
using ART.BE.App.Hubs;
using ART.BE.App.Converters;
using ART.BE.App.HealthChecks;
using ART.BE.App.Security;
using ART.BE.IL.SystemLogs;
using ART.BE.IL.Traffic;
using ART.BE.App.Middlewares;
using ART.BE.BL;
using ART.BE.BL.IdentityContext.Services;
using ART.BE.BL.SystemContext.Services;
using ART.BE.DL;
using ART.BE.IL;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using System.Threading.RateLimiting;
using Microsoft.Extensions.FileProviders;
using Microsoft.OpenApi.Models;

Env.TraversePath().Load();
Console.OutputEncoding = System.Text.Encoding.UTF8;
Console.InputEncoding = System.Text.Encoding.UTF8;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddControllersWithViews();
builder.Services.AddSwaggerGen(options =>
{
    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.ApiKey,
        Scheme = "Bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "Nhập 'Bearer [space] token' của bạn vào ô dưới đây."
    });

    options.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference
                {
                    Type = ReferenceType.SecurityScheme,
                    Id = "Bearer"
                }
            },
            Array.Empty<string>()
        }
    });
});
builder.Services.AddRouting(options =>
{
    options.LowercaseUrls = true;
});
builder.Services.Configure<ApiBehaviorOptions>(options =>
{
    options.SuppressModelStateInvalidFilter = true;
});
builder.Services.AddControllers(options =>
{
    options.Filters.Add<PermissionAuthorizationFilter>();   // phân quyền theo vai trò cho mọi API
    options.Filters.Add<ValidationFilter>();
    options.Filters.Add<AuditFilter>();                     // nhật ký thao tác ghi dữ liệu (logs/audit-*.log)
})
.AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new UtcDateTimeConverter()));
builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    // Đăng nhập: tối đa 10 lần / phút / IP (lớp ngoài; lớp trong là khóa tạm theo tài khoản ở UserService)
    o.AddPolicy("login", ctx => RateLimitPartition.GetFixedWindowLimiter(
        ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 10, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
});
builder.Services.AddHealthChecks().AddCheck<HealthCheck>("deps");
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddMemoryCache();
builder.Services.AddScoped<PermissionScanner>();
// Sau reverse proxy (nginx...) đặt TRUST_FORWARDED_HEADERS=true để lấy IP thật từ X-Forwarded-For.
// Chỉ bật khi app không mở trực tiếp ra Internet, nếu không client có thể giả mạo IP.
if (string.Equals(Environment.GetEnvironmentVariable("TRUST_FORWARDED_HEADERS"), "true", StringComparison.OrdinalIgnoreCase))
{
    builder.Services.Configure<Microsoft.AspNetCore.Builder.ForwardedHeadersOptions>(o =>
    {
        o.ForwardedHeaders = Microsoft.AspNetCore.HttpOverrides.ForwardedHeaders.XForwardedFor | Microsoft.AspNetCore.HttpOverrides.ForwardedHeaders.XForwardedProto;
        o.KnownNetworks.Clear();
        o.KnownProxies.Clear();
    });
}
builder.Services.AddHttpContextAccessor();
builder.Services.AddSignalR()
    .AddJsonProtocol(o => o.PayloadSerializerOptions.Converters.Add(new UtcDateTimeConverter()));                            
builder.Services.AddHostedService<RunEventForwarder>();
builder.Services.AddHostedService<MonitorEventForwarder>();

// Đăng ký DI cho DL, BL và IL
builder.Services.AddDL(builder.Configuration).AddInterceptors(builder.Configuration);
builder.Services.AddBL(builder.Configuration);
builder.Services.AddIL(builder.Configuration);
builder.Services.AddTransient<CatchExceptionMiddleware>();
builder.Services.AddTransient<CookieToBearerMiddleware>();

var app = builder.Build();

if (string.Equals(Environment.GetEnvironmentVariable("TRUST_FORWARDED_HEADERS"), "true", StringComparison.OrdinalIgnoreCase))
    app.UseForwardedHeaders();
app.UseMiddleware<TrafficMiddleware>();     // chặn IP, giới hạn request, thống kê (ngoài CatchException để thấy status cuối cùng; file tĩnh tự bị bỏ qua theo đuôi file)
app.UseMiddleware<CatchExceptionMiddleware>();
app.UseMiddleware<CookieToBearerMiddleware>();
if (!app.Environment.IsDevelopment())
{
    //app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}
else
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

//app.UseHttpsRedirection();
app.UseStaticFiles();
var publicUploadsDir = Path.Combine(AppContext.BaseDirectory, "uploads", "public");
Directory.CreateDirectory(publicUploadsDir); // PhysicalFileProvider ném lỗi nếu thư mục chưa tồn tại
app.UseStaticFiles(new StaticFileOptions
{
    FileProvider = new PhysicalFileProvider(publicUploadsDir),
    RequestPath = "/uploads/public"
});

app.UseRouting();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");
app.MapControllers();
var healthOptions = new Microsoft.AspNetCore.Diagnostics.HealthChecks.HealthCheckOptions { ResponseWriter = HealthResponseWriter.WriteAsync };
app.MapHealthChecks("/health", healthOptions).AllowAnonymous();
app.MapHealthChecks("/api/health", healthOptions).AllowAnonymous();
app.MapHub<JobHub>("/hubs/jobs");
app.MapHub<MonitorHub>("/hubs/monitor");
using (var scope = app.Services.CreateScope())
{
    var seeder = scope.ServiceProvider.GetRequiredService<DbChecker>();
    await seeder.InitAsync();

    var setting = scope.ServiceProvider.GetRequiredService<ISettingService>();
    await setting.InitSettingsAsync();

    var userService = scope.ServiceProvider.GetRequiredService<IUserService>();
    await userService.InitDefaultAsync();

    // Quét các action của API vào bảng Permissions (sau migrate, trước khi nhận request)
    var permissionScanner = scope.ServiceProvider.GetRequiredService<PermissionScanner>();
    await permissionScanner.ScanAsync();
}
app.Run();
