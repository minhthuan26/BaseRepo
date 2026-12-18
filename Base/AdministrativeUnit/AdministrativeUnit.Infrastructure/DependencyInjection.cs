using AdministrativeUnit.Application.Interfaces;
using AdministrativeUnit.Infrastructure.DBContext;
using AdministrativeUnit.Infrastructure.Repositories;
using CommonLibs.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using System.IdentityModel.Tokens.Jwt;

namespace AdministrativeUnit.Infrastructure
{
    public static class DependencyInjection
    {
        public static IServiceCollection AddAdministrativeUnitInfrastructure(this IServiceCollection services, IConfiguration configuration)
        {
            services.AddEnsureServiceRunning();

            services.AddCommonServices<AdministrativeUnitDbContext>(configuration, "AdministrativeUnit.Application");

            services.AddScoped<JwtSecurityTokenHandler>();
            services.AddScoped<IProvinceRepository, ProvinceRepository>();
            services.AddScoped<IWardRepository, WardRepository>();

            return services;
        }
    }
}
