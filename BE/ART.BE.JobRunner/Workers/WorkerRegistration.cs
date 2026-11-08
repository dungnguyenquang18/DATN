using ART.BE.IL.BackgroundJob.Worker;
using System.Reflection;

namespace ART.BE.JobRunner.Workers
{
    public static class WorkerRegistration
    {
        /// <summary>
        /// Quét assembly, đăng ký mọi lớp cài đặt IWorker (không abstract). Thêm worker mới chỉ cần tạo một lớp.
        /// Worker được đăng ký scoped: mỗi lần chạy một run dùng instance riêng.
        /// </summary>
        public static IServiceCollection AddWorkers(this IServiceCollection services, Assembly assembly)
        {
            var types = assembly.GetTypes()
                .Where(t => t is { IsClass: true, IsAbstract: false } && typeof(IWorker).IsAssignableFrom(t))
                .OrderBy(t => t.Name);

            foreach (var type in types)
                services.AddScoped(typeof(IWorker), type);

            return services;
        }
    }
}
