using CommonLibs.BaseDbContext;
using CommonLibs.Options;
using CommonLibs.Utils;
using Microsoft.AspNetCore.Builder.Extensions;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using StackExchange.Redis;
using System;
using System.Collections.Generic;
using System.IdentityModel.Tokens.Jwt;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;

namespace CommonLibs.Services
{
    public static class ServiceCollectionExtensions
    {
        private static AppOptions LoadOptions(IConfiguration configuration)
        {
            var applicationSection = configuration.GetSection("Application");

            var appOptions = new AppOptions();
            applicationSection.Bind(appOptions);

            appOptions.ActualAccessKey =
                EnvironmentHelper.Get(appOptions.AccessKey)
                ?? throw new AppException(
                    $"Biến môi trường '{appOptions.AccessKey}' cho AccessKey bị thiếu.",
                    HttpStatusCode.InternalServerError);

            appOptions.ActualRefreshKey =
                EnvironmentHelper.Get(appOptions.RefreshKey)
                ?? throw new AppException(
                    $"Biến môi trường '{appOptions.RefreshKey}' cho RefreshKey bị thiếu.",
                    HttpStatusCode.InternalServerError);

            appOptions.ActualAccessKeyByte =
                Convert.FromBase64String(appOptions.ActualAccessKey);

            appOptions.ActualRefreshKeyByte =
                Convert.FromBase64String(appOptions.ActualRefreshKey);

            appOptions.ActualAudience =
                EnvironmentHelper.Get(appOptions.Audience)
                ?? throw new AppException(
                    $"Biến môi trường '{appOptions.Audience}' cho Audience bị thiếu.",
                    HttpStatusCode.InternalServerError);

            appOptions.ActualIssuer =
                EnvironmentHelper.Get(appOptions.Issuer)
                ?? throw new AppException(
                    $"Biến môi trường '{appOptions.Issuer}' cho Issuer bị thiếu.",
                    HttpStatusCode.InternalServerError);

            appOptions.ActualPrivateKey =
                EnvironmentHelper.Get(appOptions.PrivateKey)
                ?? throw new AppException(
                    $"Biến môi trường '{appOptions.PrivateKey}' cho PrivateKey bị thiếu.",
                    HttpStatusCode.InternalServerError);

            appOptions.ActualPublicKey =
                EnvironmentHelper.Get(appOptions.PublicKey)
                ?? throw new AppException(
                    $"Biến môi trường '{appOptions.PublicKey}' cho PublicKey bị thiếu.",
                    HttpStatusCode.InternalServerError);

            return appOptions;
        }

        public static IServiceCollection AddCommonServices<TDbContext>(this IServiceCollection services, IConfiguration configuration, string assembly) where TDbContext : DbContext
        {
            services.AddHttpContextAccessor();

            services.AddHttpClient<HttpServiceHttpClient>();

            services.AddSingleton<GrpcClientHelper>();

            services.AddScoped<IAuditContext, AuditContext>();

            var appOptions = LoadOptions(configuration);

            services.AddSingleton<IOptions<AppOptions>>(Microsoft.Extensions.Options.Options.Create(appOptions));

            services.AddScoped<IJwtTokenService>(sp =>
            {
                var httpContextAccessor = sp.GetRequiredService<IHttpContextAccessor>();
                var options = sp.GetRequiredService<IOptions<AppOptions>>();
                var tokenHandler = new JwtSecurityTokenHandler();
                return new JwtTokenService(tokenHandler, httpContextAccessor, options, appOptions.ApplicationId);
            });

            if (!string.IsNullOrEmpty(appOptions.RedisConnectionString))
            {
                RedisHelper.Initialize(appOptions.RedisConnectionString, appOptions.ApplicationId);
                services.AddSingleton<IConnectionMultiplexer>(sp =>
                    ConnectionMultiplexer.Connect(appOptions.RedisConnectionString));

                services.AddSingleton<IRedisService, RedisService>();
            }

            if (!string.IsNullOrEmpty(appOptions.RabbitMqConnectionString))
            {
                services.AddSingleton<IRabbitMQService>(sp =>
                {
                    return new RabbitMQService(appOptions.RabbitMqConnectionString);
                });
                AddServiceDiscovery(services);
            }

            var applicationAssembly = Assembly.Load(assembly);
            services.AddMediatR(cfg => cfg.RegisterServicesFromAssembly(applicationAssembly));
            services.AddAutoMapper(cfg => { }, applicationAssembly);

            services.AddSingleton<ISqlConnectionFactory, SqlConnectionFactory>();
            using var loggerFactory = LoggerFactory.Create(loggingBuilder => loggingBuilder.AddConsole());
            var tempLogger = loggerFactory.CreateLogger<SqlConnectionFactory>();
            var temporaryFactory = new SqlConnectionFactory(configuration, tempLogger);
            string resolvedConnectionString = temporaryFactory.GetConnectionString();
            services.AddSharedDbContext<TDbContext>(resolvedConnectionString);

            return services;
        }

        /// <summary>
        /// Kích hoạt tính năng Service Discovery (Đăng ký IP/Port lên Redis và bắn sự kiện qua RabbitMQ)
        /// </summary>
        public static IServiceCollection AddServiceDiscovery(this IServiceCollection services)
        {
            services.AddHostedService<ServiceDiscoveryHostedService>();
            return services;
        }

        /// <summary>
        /// Kích hoạt tính năng tự động kiểm tra và khởi chạy Windows Service phụ thuộc lúc Startup
        /// </summary>
        /// <param name="sectionName">Tên key cấu hình trong appsettings.json (Mặc định là "WindowsServiceDependencies")</param>
        public static IServiceCollection AddEnsureServiceRunning(this IServiceCollection services, string sectionName = "WindowsServiceDependencies")
        {
            services.AddHostedService<EnsureServiceRun>(provider =>
            {
                var configuration = provider.GetRequiredService<IConfiguration>();
                var logger = provider.GetRequiredService<ILogger<EnsureServiceRun>>();

                return new EnsureServiceRun(configuration, logger, sectionName);
            });

            return services;
        }
    }
}
