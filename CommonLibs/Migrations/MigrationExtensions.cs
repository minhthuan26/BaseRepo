using CommonLibs.Utils;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using System.Net;

namespace CommonLibs.Migrations;

/// <summary>
/// Extension method cho IHost để chạy database migration khi service khởi động.
/// </summary>
public static class MigrationExtensions
{
    public static async Task RunDatabaseMigrationsAsync(this IHost host, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(host);

        IConfiguration configuration = host.Services.GetRequiredService<IConfiguration>();
        ILoggerFactory loggerFactory = host.Services.GetRequiredService<ILoggerFactory>();

        string? serviceName = configuration["Application:ApplicationId"];
        if (string.IsNullOrWhiteSpace(serviceName))
        {
            throw new AppException(
                "[Migration_Extensions_RunDatabaseMigrationsAsync-01] Application:ApplicationId configuration is missing.",
                HttpStatusCode.InternalServerError);
        }

        SqlConnectionFactory sqlConnectionFactory = host.Services.GetService<SqlConnectionFactory>()
            ?? new SqlConnectionFactory(configuration, loggerFactory.CreateLogger<SqlConnectionFactory>());

        string connectionString = sqlConnectionFactory.GetConnectionString();
        string migrationsDirectory = Path.Combine(AppContext.BaseDirectory, "Migrations");

        var runner = new DatabaseMigrationRunner(loggerFactory.CreateLogger<DatabaseMigrationRunner>());
        await runner.RunAsync(serviceName, connectionString, migrationsDirectory, cancellationToken);
    }
}
