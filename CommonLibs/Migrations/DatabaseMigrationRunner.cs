using CommonLibs.Utils;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Logging;
using System.Data;
using System.Diagnostics;
using System.Net;

namespace CommonLibs.Migrations;

/// <summary>
/// Thực thi migration SQL Server tự động khi service khởi động:
/// tạo DB (nếu chưa có) -> khóa phiên -> tạo bảng SchemaMigration -> kiểm tra checksum/thứ tự -> chạy script chưa áp dụng.
/// </summary>
public sealed class DatabaseMigrationRunner
{
    private const string AppLockResource = "SchemaMigration";
    private const int AppLockTimeoutMs = 60000;
    private const int BatchCommandTimeoutSeconds = 300;

    private readonly ILogger<DatabaseMigrationRunner> _logger;

    public DatabaseMigrationRunner(ILogger<DatabaseMigrationRunner> logger)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task RunAsync(
        string serviceName,
        string connectionString,
        string migrationsDirectory,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(serviceName))
        {
            throw new AppException(
                "[Migration_Runner_RunAsync-01] Application:ApplicationId configuration is missing.",
                HttpStatusCode.InternalServerError);
        }

        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new AppException(
                "[Migration_Runner_RunAsync-02] Database connection string is missing.",
                HttpStatusCode.InternalServerError);
        }

        var targetBuilder = new SqlConnectionStringBuilder(connectionString);
        string databaseName = targetBuilder.InitialCatalog;
        if (string.IsNullOrWhiteSpace(databaseName))
        {
            throw new AppException(
                "[Migration_Runner_RunAsync-03] Target database name (InitialCatalog) is missing in connection string.",
                HttpStatusCode.InternalServerError);
        }

        await EnsureDatabaseExistsAsync(targetBuilder, databaseName, cancellationToken);

        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);

        bool lockAcquired = false;
        try
        {
            await AcquireAppLockAsync(connection, cancellationToken);
            lockAcquired = true;

            await EnsureSchemaMigrationTableAsync(connection, cancellationToken);

            IReadOnlyList<MigrationScript> scripts = MigrationScriptLoader.Load(migrationsDirectory);
            if (scripts.Count == 0)
            {
                _logger.LogInformation("Migration {Service}: no migrations found.", serviceName);
                return;
            }

            Dictionary<int, AppliedMigrationRecord> appliedHistory =
                await GetAppliedMigrationsAsync(connection, serviceName, cancellationToken);

            WarnMissingAppliedScripts(serviceName, appliedHistory, scripts);

            (List<MigrationScript> pendingScripts, int skippedCount) =
                ValidateAndSelectPendingScripts(serviceName, appliedHistory, scripts);

            foreach (MigrationScript script in pendingScripts)
            {
                await ExecuteMigrationScriptAsync(connection, serviceName, script, cancellationToken);
            }

            _logger.LogInformation(
                "Migrations for {Service} completed: {AppliedCount} applied, {SkippedCount} skipped.",
                serviceName,
                pendingScripts.Count,
                skippedCount);
        }
        finally
        {
            if (lockAcquired)
            {
                await ReleaseAppLockAsync(connection, serviceName);
            }
        }
    }

    private async Task EnsureDatabaseExistsAsync(
        SqlConnectionStringBuilder targetBuilder,
        string databaseName,
        CancellationToken cancellationToken)
    {
        var masterBuilder = new SqlConnectionStringBuilder(targetBuilder.ConnectionString)
        {
            InitialCatalog = "master"
        };

        try
        {
            await using var masterConnection = new SqlConnection(masterBuilder.ConnectionString);
            await masterConnection.OpenAsync(cancellationToken);

            await using var cmd = masterConnection.CreateCommand();
            cmd.CommandText = """
                IF DB_ID(@dbName) IS NULL
                BEGIN
                    DECLARE @sql NVARCHAR(MAX) = N'CREATE DATABASE ' + QUOTENAME(@dbName);
                    EXEC sp_executesql @sql;
                END
                """;
            cmd.Parameters.Add(new SqlParameter("@dbName", SqlDbType.NVarChar, 128) { Value = databaseName });

            await cmd.ExecuteNonQueryAsync(cancellationToken);
        }
        catch (SqlException ex) when (ex.Number == 1801)
        {
            // 1801: Database already exists (service khác cùng dùng DB này vừa tạo xong)
            _logger.LogInformation("Database '{DatabaseName}' already exists (concurrent creation ignored).", databaseName);
        }
        catch (SqlException ex) when (ex.Number is 262 or 229 or 230 or 297 or 916 or 15247)
        {
            throw new AppException(
                $"[Migration_Runner_EnsureDatabaseExistsAsync-01] Insufficient SQL permissions to CREATE DATABASE '{databaseName}' (SQL error {ex.Number}): {ex.Message}",
                ex,
                HttpStatusCode.InternalServerError);
        }
        catch (SqlException ex)
        {
            throw new AppException(
                $"[Migration_Runner_EnsureDatabaseExistsAsync-02] Failed to ensure database '{databaseName}' exists (SQL error {ex.Number}): {ex.Message}",
                ex,
                HttpStatusCode.InternalServerError);
        }
    }

    private static async Task AcquireAppLockAsync(SqlConnection connection, CancellationToken cancellationToken)
    {
        await using var cmd = connection.CreateCommand();
        cmd.CommandType = CommandType.StoredProcedure;
        cmd.CommandText = "sp_getapplock";
        cmd.CommandTimeout = (AppLockTimeoutMs / 1000) + 10;
        cmd.Parameters.Add(new SqlParameter("@Resource", SqlDbType.NVarChar, 255) { Value = AppLockResource });
        cmd.Parameters.Add(new SqlParameter("@LockMode", SqlDbType.VarChar, 32) { Value = "Exclusive" });
        cmd.Parameters.Add(new SqlParameter("@LockOwner", SqlDbType.VarChar, 32) { Value = "Session" });
        cmd.Parameters.Add(new SqlParameter("@LockTimeout", SqlDbType.Int) { Value = AppLockTimeoutMs });

        var returnParam = new SqlParameter("@ReturnValue", SqlDbType.Int)
        {
            Direction = ParameterDirection.ReturnValue
        };
        cmd.Parameters.Add(returnParam);

        await cmd.ExecuteNonQueryAsync(cancellationToken);

        int result = returnParam.Value is int val ? val : -999;
        if (result < 0)
        {
            throw new AppException(
                $"[Migration_Runner_AcquireAppLockAsync-01] Could not acquire migration lock '{AppLockResource}' (sp_getapplock returned {result}).",
                HttpStatusCode.InternalServerError);
        }
    }

    private async Task ReleaseAppLockAsync(SqlConnection connection, string serviceName)
    {
        try
        {
            await using var cmd = connection.CreateCommand();
            cmd.CommandType = CommandType.StoredProcedure;
            cmd.CommandText = "sp_releaseapplock";
            cmd.Parameters.Add(new SqlParameter("@Resource", SqlDbType.NVarChar, 255) { Value = AppLockResource });
            cmd.Parameters.Add(new SqlParameter("@LockOwner", SqlDbType.VarChar, 32) { Value = "Session" });

            await cmd.ExecuteNonQueryAsync(CancellationToken.None);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to release migration lock '{Resource}' for service {Service}.", AppLockResource, serviceName);
        }
    }

    private static async Task EnsureSchemaMigrationTableAsync(SqlConnection connection, CancellationToken cancellationToken)
    {
        await using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            IF OBJECT_ID(N'dbo.SchemaMigration', N'U') IS NULL
            CREATE TABLE dbo.SchemaMigration (
                [Service]     NVARCHAR(100)  NOT NULL,
                [Version]     INT            NOT NULL,
                [Name]        NVARCHAR(200)  NOT NULL,
                [Checksum]    CHAR(64)       NOT NULL,
                [AppliedDate] DATETIME2(3)   NOT NULL CONSTRAINT DF_SchemaMigration_AppliedDate DEFAULT SYSDATETIME(),
                [ExecutionMs] INT            NOT NULL,
                CONSTRAINT PK_SchemaMigration PRIMARY KEY CLUSTERED ([Service], [Version])
            );
            """;

        await cmd.ExecuteNonQueryAsync(cancellationToken);
    }

    private static async Task<Dictionary<int, AppliedMigrationRecord>> GetAppliedMigrationsAsync(
        SqlConnection connection,
        string serviceName,
        CancellationToken cancellationToken)
    {
        var applied = new Dictionary<int, AppliedMigrationRecord>();

        await using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            SELECT [Version], [Name], [Checksum]
            FROM dbo.SchemaMigration
            WHERE [Service] = @Service
            ORDER BY [Version] ASC;
            """;
        cmd.Parameters.Add(new SqlParameter("@Service", SqlDbType.NVarChar, 100) { Value = serviceName });

        await using SqlDataReader reader = await cmd.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            int version = reader.GetInt32(0);
            string name = reader.GetString(1);
            string checksum = reader.GetString(2).Trim();
            applied[version] = new AppliedMigrationRecord(version, name, checksum);
        }

        return applied;
    }

    private void WarnMissingAppliedScripts(
        string serviceName,
        Dictionary<int, AppliedMigrationRecord> appliedHistory,
        IReadOnlyList<MigrationScript> scripts)
    {
        var diskVersions = new HashSet<int>(scripts.Select(s => s.Version));
        foreach (AppliedMigrationRecord record in appliedHistory.Values)
        {
            if (!diskVersions.Contains(record.Version))
            {
                _logger.LogWarning(
                    "Migration {Service} V{Version} ({Name}) was previously applied but its script file is missing from Migrations/.",
                    serviceName,
                    record.Version,
                    record.Name);
            }
        }
    }

    private static (List<MigrationScript> Pending, int SkippedCount) ValidateAndSelectPendingScripts(
        string serviceName,
        Dictionary<int, AppliedMigrationRecord> appliedHistory,
        IReadOnlyList<MigrationScript> scripts)
    {
        int maxAppliedVersion = appliedHistory.Count > 0 ? appliedHistory.Keys.Max() : 0;
        var pending = new List<MigrationScript>();
        int skippedCount = 0;

        foreach (MigrationScript script in scripts)
        {
            if (appliedHistory.TryGetValue(script.Version, out AppliedMigrationRecord? applied))
            {
                if (!string.Equals(applied.Checksum, script.Checksum, StringComparison.OrdinalIgnoreCase))
                {
                    throw new AppException(
                        $"[Migration_Runner_Validate-01] Checksum mismatch for migration {serviceName} V{script.Version:D3} ({script.FileName}). Applied migrations must not be modified.",
                        HttpStatusCode.InternalServerError);
                }

                skippedCount++;
                continue;
            }

            if (script.Version < maxAppliedVersion)
            {
                throw new AppException(
                    $"[Migration_Runner_Validate-02] Out-of-order migration {serviceName} V{script.Version:D3} ({script.FileName}) is lower than max applied version V{maxAppliedVersion:D3}.",
                    HttpStatusCode.InternalServerError);
            }

            pending.Add(script);
        }

        return (pending, skippedCount);
    }

    private async Task ExecuteMigrationScriptAsync(
        SqlConnection connection,
        string serviceName,
        MigrationScript script,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<string> batches = SqlBatchSplitter.Split(script.Content);
        var stopwatch = Stopwatch.StartNew();

        await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(cancellationToken);
        int batchIndex = 0;

        try
        {
            foreach (string batch in batches)
            {
                batchIndex++;
                await using var cmd = connection.CreateCommand();
                cmd.Transaction = transaction;
                cmd.CommandText = batch;
                cmd.CommandTimeout = BatchCommandTimeoutSeconds;
                await cmd.ExecuteNonQueryAsync(cancellationToken);
            }

            stopwatch.Stop();
            int executionMs = (int)Math.Min(stopwatch.ElapsedMilliseconds, int.MaxValue);

            await using var insertCmd = connection.CreateCommand();
            insertCmd.Transaction = transaction;
            insertCmd.CommandText = """
                INSERT INTO dbo.SchemaMigration ([Service], [Version], [Name], [Checksum], [ExecutionMs])
                VALUES (@Service, @Version, @Name, @Checksum, @ExecutionMs);
                """;
            insertCmd.Parameters.Add(new SqlParameter("@Service", SqlDbType.NVarChar, 100) { Value = serviceName });
            insertCmd.Parameters.Add(new SqlParameter("@Version", SqlDbType.Int) { Value = script.Version });
            insertCmd.Parameters.Add(new SqlParameter("@Name", SqlDbType.NVarChar, 200) { Value = script.Name });
            insertCmd.Parameters.Add(new SqlParameter("@Checksum", SqlDbType.Char, 64) { Value = script.Checksum });
            insertCmd.Parameters.Add(new SqlParameter("@ExecutionMs", SqlDbType.Int) { Value = executionMs });

            await insertCmd.ExecuteNonQueryAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            _logger.LogInformation(
                "Migration {Service} V{Version} {FileName} applied in {Ms}ms",
                serviceName,
                script.Version,
                script.FileName,
                executionMs);
        }
        catch (SqlException ex)
        {
            await SafeRollbackAsync(transaction, script.FileName);
            throw new AppException(
                $"[Migration_Runner_ExecuteMigrationScriptAsync-01] Migration failed for '{script.FileName}' at batch {batchIndex} (SQL error {ex.Number}): {ex.Message}",
                ex,
                HttpStatusCode.InternalServerError);
        }
        catch (Exception ex) when (ex is not AppException)
        {
            await SafeRollbackAsync(transaction, script.FileName);
            throw new AppException(
                $"[Migration_Runner_ExecuteMigrationScriptAsync-02] Migration failed for '{script.FileName}' at batch {batchIndex}: {ex.Message}",
                ex,
                HttpStatusCode.InternalServerError);
        }
    }

    private async Task SafeRollbackAsync(SqlTransaction transaction, string fileName)
    {
        try
        {
            await transaction.RollbackAsync(CancellationToken.None);
        }
        catch (Exception rollbackEx)
        {
            _logger.LogWarning(rollbackEx, "Failed to rollback transaction for migration '{FileName}'.", fileName);
        }
    }

    private sealed record AppliedMigrationRecord(int Version, string Name, string Checksum);
}
