using ART.Simulator.Services;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddControllersWithViews();
builder.Services.AddSingleton<SimStore>();
builder.Services.AddSingleton<BackendClient>();
builder.Services.AddSingleton<SentBuffer>();
builder.Services.AddSingleton<SimulatorWorker>();
builder.Services.AddHostedService(sp => sp.GetRequiredService<SimulatorWorker>());

var app = builder.Build();
app.UseStaticFiles();
app.UseRouting();
app.MapControllerRoute("default", "{controller=Sim}/{action=Index}/{id?}");
app.Run();
