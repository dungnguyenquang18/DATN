using ART.BE.BL.Base;
using ART.BE.BL.Base.Impl;
using ART.BE.BL.IdentityContext.Services;
using ART.BE.BL.IdentityContext.Services.Impl;
using ART.BE.BL.SystemContext.Services;
using ART.BE.BL.SystemContext.Services.Impl;
using Mapster;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using System.Reflection;

namespace ART.BE.BL
{
    public static class DI
    {
        public static IServiceCollection AddBL(this IServiceCollection services, IConfiguration configuration)
        {
            TypeAdapterConfig.GlobalSettings.Scan(Assembly.GetExecutingAssembly());

            services.AddScoped(typeof(ICRUDServiceReadonly<>), typeof(CRUDServiceReadonly<>));
            services.AddScoped(typeof(ICRUDService<>), typeof(CRUDService<>));
            services.AddScoped<IUserService, UserService>();
            services.AddScoped<ISettingService, SettingService>();
            services.AddScoped<DeviceContext.Services.IDeviceService, DeviceContext.Services.Impl.DeviceService>();
            services.AddScoped<ModelContext.Services.IModelVersionService, ModelContext.Services.Impl.ModelVersionService>();
            services.AddScoped<ModelContext.Services.ILogDictionaryService, ModelContext.Services.Impl.LogDictionaryService>();
            services.AddScoped<InferenceContext.Services.IAlertPolicyService, InferenceContext.Services.Impl.AlertPolicyService>();
            services.AddScoped<JobContext.Services.IJobRunnerHostService, ART.BE.BL.JobContext.Services.Impl.JobRunnerHostService>();

            return services;
        }


    }
}
