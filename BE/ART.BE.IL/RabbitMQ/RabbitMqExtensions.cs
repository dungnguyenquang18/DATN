using ART.BE.BL.JobContext.Services;
using ART.BE.Shared.Utils;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;

namespace ART.BE.IL.RabbitMQ
{
    public static class RabbitMqExtensions
    {
        public static IServiceCollection AddRabbitMqJobs(this IServiceCollection services)
        {
            services.AddSingleton<IConnection>(_ =>
            {
                var factory = new ConnectionFactory
                {
                    HostName = EnvUtil.Get("RABBITMQ_HOST")!,
                    Port = int.Parse(EnvUtil.Get("RABBITMQ_PORT")!),
                    UserName = EnvUtil.Get("RABBITMQ_USER")!,
                    Password = EnvUtil.Get("RABBITMQ_PASSWORD")!,
                    VirtualHost = EnvUtil.Get("RABBITMQ_VHOST")!,
                    AutomaticRecoveryEnabled = true
                };
                var conn = factory.CreateConnectionAsync().GetAwaiter().GetResult();
                RabbitTopology.DeclareAsync(conn).GetAwaiter().GetResult();
                return conn;
            });

            services.AddSingleton<IJobPublisher, JobPublisher>();
            return services;
        }
    
        
    }
}
