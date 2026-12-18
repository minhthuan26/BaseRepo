using CommonLibs.Options;
using CommonLibs.Services;
using CommonLibs.Utils;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Site.Application.Interfaces;
using Site.Infrastructure.DBContext;
using Site.Infrastructure.Repositories;
using System.IdentityModel.Tokens.Jwt;
using System.Reflection;

namespace Site.Infrastructure
{
    public static class DependencyInjection
    {
        public static IServiceCollection AddSiteInfrastructure(this IServiceCollection services, IConfiguration configuration)
        {
            services.AddEnsureServiceRunning();

            services.AddCommonServices<SiteDbContext>(configuration, "Site.Application");

            services.AddScoped<JwtSecurityTokenHandler>();
            services.AddScoped<ISiteRepository, SiteRepository>();
            services.AddScoped<IModuleRepository, ModuleRepository>();
            services.AddScoped<IRoleRepository, RoleRepository>();
            services.AddScoped<IFunctionRepository, FunctionRepository>();
            services.AddScoped<IRoleFunctionRepository, RoleFunctionRepository>();
            services.AddScoped<IScreenRepository, ScreenRepository>();
            services.AddScoped<IUserRoleRepository, UserRoleRepository>();
            services.AddScoped<IPermissionRepository, PermissionRepository>();
            services.AddScoped<ISiteModuleRepository, SiteModuleRepository>();

            return services;
        }
    }
}
