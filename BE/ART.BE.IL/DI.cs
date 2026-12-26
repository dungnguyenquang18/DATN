﻿using CloudinaryDotNet;
using ART.BE.BL.IdentityContext.Services;
using ART.BE.BL.JobContext.Services;
using ART.BE.BL.ResourceContext.Services;
using ART.BE.BL.SystemContext.Services;
using ART.BE.IL.BackgroundJob;
using ART.BE.IL.Dashboard;
using ART.BE.IL.FusionCache;
using ART.BE.IL.Identity;
using ART.BE.IL.Inference;
using ART.BE.IL.JWT;
using ART.BE.IL.Mail;
using ART.BE.IL.RabbitMQ;
using ART.BE.IL.SystemLogs;
using ART.BE.IL.Storage;
using ART.BE.IL.Traffic;
using ART.BE.Shared.Exceptions;
using ART.BE.Shared.Utils;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Caching.StackExchangeRedis;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using Serilog;
using StackExchange.Redis;
using System.Text;
using ZiggyCreatures.Caching.Fusion;
using ZiggyCreatures.Caching.Fusion.Backplane.StackExchangeRedis;
using ZiggyCreatures.Caching.Fusion.Serialization.SystemTextJson;

namespace ART.BE.IL
{
    public static class DI
    {
        public static IServiceCollection AddIL(this IServiceCollection services, IConfiguration configuration)
        {
            var redisConnStr = EnvUtil.Get(EnvNames.BASE_REDIS_CONNECTION_STRING);
            var redisOptions = ConfigurationOptions.Parse(redisConnStr);
            redisOptions.AbortOnConnectFail = false;

            services.AddSingleton<IConnectionMultiplexer>(sp => ConnectionMultiplexer.Connect(redisOptions));

            services.Configure<JwtConfig>(configuration.GetSection("JwtConfig"));
            services.AddSerilog(configuration);
            services.AddScoped<ITokenService, JwtTokenService>();
            services.AddIdentity(configuration);
            services.AddScoped<IPermissionService, PermissionService>();
            services.AddFusionCache(configuration);
            services.AddMail(configuration);
            services.AddCloudinary(configuration);
            services.AddLocalFileSave(configuration);
            services.AddBackgoundJob(configuration);
            services.AddTraffic();
            services.AddSystemLogs();
            services.AddDashboard();

            services.AddScoped<IFileService, FileService>();

            return services;
        }

        private static IServiceCollection AddTraffic(this IServiceCollection services)
        {
            services.AddSingleton<TrafficConfigProvider>();
            services.AddSingleton<IpBlockService>();
            services.AddSingleton<TrafficStats>();
            services.AddScoped<ITrafficAdminService, TrafficAdminService>();
            return services;
        }

        private static IServiceCollection AddSystemLogs(this IServiceCollection services)
        {
            services.AddSingleton<SystemLogService>();
            services.AddSingleton<LogConfigProvider>();
            return services;
        }

        private static IServiceCollection AddDashboard(this IServiceCollection services)
        {
            services.AddScoped<IDashboardService, DashboardService>();
            services.AddInference();
            return services;
        }

        private static IServiceCollection AddBackgoundJob(this IServiceCollection services, IConfiguration configuration)
        {
            services.AddScoped<IJobService, JobService>();
            services.AddRabbitMqJobs();
            services.AddRunLive();
            services.AddHostedService<JobSchedulerService>();   // tạo run theo cron
            services.AddHostedService<JobWatchdogService>();    // dọn run mồ côi khi runner chết
            return services;
        }

        private static IServiceCollection AddLocalFileSave(this IServiceCollection services, IConfiguration configuration)
        {
            services.AddSingleton<LocalStorageService>();

            return services;
        }

        private static IServiceCollection AddCloudinary(this IServiceCollection services, IConfiguration configuration)
        {
            // Lazy: không dùng tải ảnh thì để trống CLOUDINARY_*, App vẫn khởi động; thiếu cấu hình chỉ báo lỗi khi tải ảnh
            services.AddSingleton(_ => new Lazy<Cloudinary>(() =>
            {
                var account = new Account(
                    EnvUtil.Get("CLOUDINARY_CLOUD_NAME"),
                    EnvUtil.Get("CLOUDINARY_API_KEY"),
                    EnvUtil.Get("CLOUDINARY_API_SECRET"));

                var cloudinary = new Cloudinary(account);
                cloudinary.Api.Secure = true;
                return cloudinary;
            }));
            services.AddSingleton<CloudinaryStorageService>();

            return services;
        }

        private static IServiceCollection AddMail(this IServiceCollection services, IConfiguration configuration)
        {
            services.AddScoped<IMailService, MailService>();
            return services;
        }

        private static IServiceCollection AddFusionCache(this IServiceCollection services, IConfiguration configuration)
        {
            services.AddFusionCache()
                .WithDefaultEntryOptions(options =>
                {
                    options.Duration = TimeSpan.FromMinutes(10);
                })
                .WithSerializer(new FusionCacheSystemTextJsonSerializer())
                .WithDistributedCache(new RedisCache(new RedisCacheOptions
                {
                    Configuration = EnvUtil.Get(EnvNames.BASE_REDIS_CONNECTION_STRING)
                }))
                .WithBackplane(new RedisBackplane(new RedisBackplaneOptions
                {
                    Configuration = EnvUtil.Get(EnvNames.BASE_REDIS_CONNECTION_STRING)
                }));

            services.AddSingleton<ICacheService, FusionCacheService>();

            return services;
        }

        private static IServiceCollection AddSerilog(this IServiceCollection services, IConfiguration configuration)
        {
            services.AddSerilog(
                new LoggerConfiguration()
                    .ReadFrom.Configuration(configuration)
                    .Enrich.FromLogContext()
                    .CreateLogger());

            return services;
        }

        private static IServiceCollection AddIdentity(this IServiceCollection services, IConfiguration configuration)
        {
            var secretKey = EnvUtil.Get(EnvNames.BASE_SECRETKEY);
            var keyBytes = Encoding.UTF8.GetBytes(secretKey);

            services.AddAuthentication(options =>
            {
                options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
                options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
            })
            .AddJwtBearer(options =>
            {
                var jwtConfig = configuration.GetSection("JwtConfig").Get<JwtConfig>();

                options.RequireHttpsMetadata = false;
                options.SaveToken = true;
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuer = jwtConfig.Issuer,
                    ValidateAudience = true,
                    ValidAudience = jwtConfig.Audience,
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = new SymmetricSecurityKey(keyBytes),
                    ValidateLifetime = true,
                    ClockSkew = TimeSpan.Zero
                };

                options.Events = new JwtBearerEvents
                {
                    OnTokenValidated = async context =>
                    {
                        var tokenService = context.HttpContext.RequestServices.GetRequiredService<ITokenService>();
                        var authHeader = context.Request.Headers["Authorization"].FirstOrDefault();
                        if (!string.IsNullOrEmpty(authHeader) && authHeader.StartsWith("Bearer "))
                        {
                            var token = authHeader["Bearer ".Length..].Trim();
                            if (await tokenService.IsRevokedToken(token))
                            {
                                context.Fail("Token đã bị thu hồi.");
                                throw CustomException.MvcViewException("Vui lòng đăng nhập để tiếp tục", "Token đã bị thu hồi.", redirectTo: "/admin/login");
                            }
                        }
                    },
                    OnChallenge = context =>
                    {
                        context.HandleResponse();
                        var detailReason = context.AuthenticateFailure?.Message ?? context.ErrorDescription ?? "Token không hợp lệ hoặc đã hết hạn.";
                        throw CustomException.MvcViewException("Vui lòng đăng nhập để tiếp tục", detailReason, redirectTo: "/admin/login");
                    },
                    OnForbidden = context =>
                    {
                        throw CustomException.MvcViewException("Tài khoản không có quyền truy cập, vui lòng thử lại", redirectTo: "/admin/login");
                    }
                };
            });

            return services;
        }
    }
}
