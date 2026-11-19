using DotNetEnv;
using ART.BE.DL;
using ART.BE.IL.BackgroundJob;
using ART.BE.IL.BackgroundJob.Worker;
using ART.BE.IL.Inference;
using ART.BE.IL.RabbitMQ;
using ART.BE.JobRunner;
using ART.BE.JobRunner.Services;
using ART.BE.JobRunner.Workers;
using Serilog;

Env.TraversePath().Load();
Console.OutputEncoding = System.Text.Encoding.UTF8;
Console.InputEncoding = System.Text.Encoding.UTF8;
var builder = Host.CreateApplicationBuilder(args);

builder.Services.AddSerilog(new LoggerConfiguration()
    .ReadFrom.Configuration(builder.Configuration)
    .Enrich.FromLogContext()
    .CreateLogger());
builder.Services.AddRawDbContext(builder.Configuration);
builder.Services.AddRabbitMqJobs();
builder.Services.AddInference();
builder.Services.AddSingleton<JobRunner>();
builder.Services.AddSingleton<HostAgent>();
builder.Services.AddWorkers(typeof(Program).Assembly);     // tự đăng ký mọi IWorker trong project này
builder.Services.AddHostedService<RunnerConsumerService>();
builder.Services.AddHostedService<LogShipperService>();     // đẩy log hệ thống của runner lên MinIO
builder.Services.AddRunLive();
builder.Services.AddSingleton<ProcessSampler>();

builder.Services.Configure<HostOptions>(o => o.ShutdownTimeout = TimeSpan.FromMinutes(5));
await builder.Build().RunAsync();