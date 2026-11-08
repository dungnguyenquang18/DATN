using ART.BE.DL;
using ART.BE.BL.Base;
using ART.BE.DL.Interceptors;
using ART.BE.Shared.Utils;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace ART.BE.DL
{
    public static class DI
    {
        public static IServiceCollection AddDL(this IServiceCollection services, IConfiguration configuration)
        {
            services.AddScoped<AuditableEntityInterceptor>();
            services.AddScoped<CacheInvalidationInterceptor>();

            services.AddDbContext<AppDbContext>((sp, options) => {
                options.AddInterceptors(
                    sp.GetRequiredService<AuditableEntityInterceptor>(),
                    sp.GetRequiredService<CacheInvalidationInterceptor>()
                );
                options.UseNpgsql(EnvUtil.Get(EnvNames.BASE_POSTGRES_CONNECTION_STRING));
            });

            services.AddScoped<IUnitOfWork, UnitOfWork>();
            services.AddScoped<DbChecker>();

            return services;
        }

        public static IServiceCollection AddRawDbContext(this IServiceCollection services, IConfiguration configuration)
        {
            services.AddDbContext<AppDbContext>((sp, options) => {
                options.UseNpgsql(EnvUtil.Get(EnvNames.BASE_POSTGRES_CONNECTION_STRING));
            });
            return services;
        }

        public static IServiceCollection AddInterceptors(this IServiceCollection services, IConfiguration configuration)
        {
            services.AddScoped<AuditableEntityInterceptor>();
            services.AddScoped<CacheInvalidationInterceptor>();

            return services;
        }
    }
}
