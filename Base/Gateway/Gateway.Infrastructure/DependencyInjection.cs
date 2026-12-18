using CommonLibs.Options;
using CommonLibs.Services;
using CommonLibs.Utils;
using EncryptionLibrary;
using Gateway.Application.Interfaces;
using Gateway.Infrastructure.DBContext;
using Gateway.Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Reflection;

namespace Gateway.Infrastructure
{
    public static class DependencyInjection
    {
        public static IServiceCollection AddGatewayInfrastructure(this IServiceCollection services, IConfiguration configuration)
        {
            services.AddEnsureServiceRunning();

            services.AddCommonServices<GatewayDbContext>(configuration, "Gateway.Application");

            services.AddScoped<JwtSecurityTokenHandler>();
            services.AddScoped<IAuthorizationRepository, AuthorizationRepository>();
            services.AddScoped<IUserRepository, UserRepository>();

            return services;
        }
    }
}
