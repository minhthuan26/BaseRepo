using CommonLibs.Options;
using EncryptionLibrary;
using Gateway.Infrastructure.DBContext;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Gateway.Infrastructure.Seeding
{
    /// <summary>
    /// Tạo sẵn tài khoản admin khi khởi động nếu tbl_Users còn trống.
    /// Password đọc từ config SeedAdmin:Password (khuyến nghị đặt qua biến môi trường SeedAdmin__Password),
    /// không có giá trị mặc định trong code. Thiếu Password thì bỏ qua.
    /// </summary>
    public static class AdminAccountSeeder
    {
        private const int MinPasswordLength = 6;
        private const string SeedBy = "seed_admin";

        public static async Task SeedAdminAccountAsync(this IHost host, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(host);

            using var scope = host.Services.CreateScope();
            var services = scope.ServiceProvider;
            var configuration = services.GetRequiredService<IConfiguration>();
            var logger = services.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(AdminAccountSeeder));

            string? password = configuration["SeedAdmin:Password"];
            if (string.IsNullOrWhiteSpace(password))
            {
                logger.LogInformation("SeedAdmin: Password is not configured, skipping admin seeding.");
                return;
            }
            if (password.Length < MinPasswordLength)
            {
                logger.LogWarning("SeedAdmin: Password must be at least {MinLength} characters long, skipping admin seeding.", MinPasswordLength);
                return;
            }

            string userId = configuration["SeedAdmin:UserId"] ?? "admin";
            string siteId = configuration["SeedAdmin:SiteId"] ?? "MAIN";
            string roleId = configuration["SeedAdmin:RoleId"] ?? "ADMIN";
            string userName = configuration["SeedAdmin:UserName"] ?? "Administrator";

            var dbContext = services.GetRequiredService<GatewayDbContext>();

            int userCount = await dbContext.ExecuteScalarAsync<int>("Select Count(1) From tbl_Users", null, cancellationToken);
            if (userCount > 0)
            {
                logger.LogInformation("SeedAdmin: tbl_Users is not empty, skipping admin seeding.");
                return;
            }

            bool roleExists = await dbContext.ExecuteScalarAsync<int>(@"
                    Select Count(1) From tbl_Roles R
                    Inner Join tbl_Site S On S.SiteId = R.SiteId
                    Where R.RoleId = @RoleId And R.SiteId = @SiteId And R.Status = 1 And S.Status = 1
                ", new { RoleId = roleId, SiteId = siteId }, cancellationToken) > 0;
            if (!roleExists)
            {
                logger.LogWarning("SeedAdmin: Site '{SiteId}' or Role '{RoleId}' does not exist, skipping admin seeding.", siteId, roleId);
                return;
            }

            var appOptions = services.GetRequiredService<IOptions<AppOptions>>().Value;
            string encryptedPassword = EncryptionUtils.EncryptData(password, appOptions.ApplicationName, appOptions.ApplicationId);

            await dbContext.ExecuteWithTransactionAsync(async () =>
            {
                await dbContext.ExecuteAsync(@"
                        Insert Into tbl_Users (UserId, SiteId, UserName, Password, CreatedDate, CreatedBy)
                        Values (@UserId, @SiteId, @UserName, @Password, @CreatedDate, @CreatedBy)
                    ", new
                {
                    UserId = userId,
                    SiteId = siteId,
                    UserName = userName,
                    Password = encryptedPassword,
                    CreatedDate = DateTime.UtcNow,
                    CreatedBy = SeedBy
                }, cancellationToken);

                await dbContext.ExecuteAsync(@"
                        Insert Into tbl_User_Role (UserId, RoleId, SiteId, Status, CreatedDate, CreatedBy)
                        Values (@UserId, @RoleId, @SiteId, 1, @CreatedDate, @CreatedBy)
                    ", new
                {
                    UserId = userId,
                    RoleId = roleId,
                    SiteId = siteId,
                    CreatedDate = DateTime.UtcNow,
                    CreatedBy = SeedBy
                }, cancellationToken);
            }, cancellationToken);

            logger.LogInformation("SeedAdmin: created account '{UserId}' in site '{SiteId}' with role '{RoleId}'.", userId, siteId, roleId);
        }
    }
}
