using ART.BE.BL.InferenceContext.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace ART.BE.IL.Inference
{
    public static class InferenceDI
    {
        /// <summary>Đăng ký dịch vụ suy luận và truy vấn dự báo. Dùng chung cho App và JobRunner (gọi nhiều lần vẫn an toàn).</summary>
        public static IServiceCollection AddInference(this IServiceCollection services)
        {
            services.TryAddSingleton(_ => InferenceOptions.FromEnvironment());
            services.TryAddSingleton<IAiInferenceClient, AiInferenceClient>();
            services.TryAddScoped<IInferenceService, InferenceService>();
            services.TryAddScoped<IPredictionQueryService, PredictionQueryService>();
            services.TryAddScoped<IDemoReplayService, DemoReplayService>();
            return services;
        }
    }
}
