using ART.BE.BL.JobContext.Live;
using ART.BE.BL.JobContext.Services;
using ART.BE.Shared.Utils;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using StackExchange.Redis;

namespace ART.BE.IL.BackgroundJob
{
    public static class RunLiveExtensions
    {
        public static IServiceCollection AddRunLive(this IServiceCollection services)
        {
            // AddIL đã đăng ký IConnectionMultiplexer; runner không gọi AddIL nên đăng ký ở đây (TryAdd tránh trùng)
            services.TryAddSingleton<IConnectionMultiplexer>(_ =>
            {
                var options = ConfigurationOptions.Parse(EnvUtil.Get(EnvNames.BASE_REDIS_CONNECTION_STRING));
                options.AbortOnConnectFail = false;
                return ConnectionMultiplexer.Connect(options);
            });
            services.AddSingleton<IRunLiveService, RedisRunLiveService>();
            services.AddSingleton<IWorkerCatalog, RedisWorkerCatalog>();
            services.AddSingleton<IHostMetricsStore, RedisHostMetricsStore>();
            return services;
        }
    }
}