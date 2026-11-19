using ART.Simulator.Services;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddControllersWithViews();
builder.Services.AddSingleton<SimStore>();
builder.Services.AddSingleton<BackendClient>();
builder.Services.AddSingleton<SentBuffer>();
builder.Services.AddSingleton<SimulatorWorker>();
builder.Services.AddHostedService(sp => sp.GetRequiredService<SimulatorWorker>());

var app = builder.Build();
// kiểm tra sống nhẹ cho run.sh/CD: không gọi BE (trang chủ có gọi /api/health của BE nên có thể chậm)
app.MapGet("/healthz", () => Results.Text("ok"));
app.UseStaticFiles();
app.UseRouting();
app.MapControllerRoute("default", "{controller=Sim}/{action=Index}/{id?}");
app.Run();
