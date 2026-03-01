using Dapper;
using GymAppManager.Application.Common;
using GymAppManager.Application.Contracts;
using GymAppManager.Infrastructure.Data;
using Microsoft.Data.Sqlite;

namespace GymAppManager.Infrastructure.Services;

public sealed class BackupService : IBackupService
{
    private readonly ISqliteConnectionFactory _connectionFactory;

    public BackupService(ISqliteConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    public Task<string> BackupAsync(string destinationDirectory, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(destinationDirectory))
        {
            throw new ArgumentException("Destination directory is required.", nameof(destinationDirectory));
        }

        Directory.CreateDirectory(destinationDirectory);
        var fileName = $"gymappmanager-backup-{DateTime.UtcNow:yyyyMMdd-HHmmss}.db";
        var backupPath = Path.Combine(destinationDirectory, fileName);
        File.Copy(_connectionFactory.DatabasePath, backupPath, overwrite: false);
        return Task.FromResult(backupPath);
    }
}

public sealed class RestoreService : IRestoreService
{
    private readonly ISqliteConnectionFactory _connectionFactory;

    public RestoreService(ISqliteConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    public async Task<OperationResult> RestoreAsync(string backupFilePath, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(backupFilePath) || !File.Exists(backupFilePath))
        {
            return OperationResult.Failure("Backup file not found.");
        }

        var compatible = await IsCompatibleAsync(backupFilePath, cancellationToken);
        if (!compatible)
        {
            return OperationResult.Failure("Backup schema version is not compatible.");
        }

        var dbPath = _connectionFactory.DatabasePath;
        var tempCurrent = $"{dbPath}.pre-restore-{DateTime.UtcNow:yyyyMMddHHmmss}.bak";

        if (File.Exists(dbPath))
        {
            File.Copy(dbPath, tempCurrent, overwrite: true);
        }

        File.Copy(backupFilePath, dbPath, overwrite: true);
        return OperationResult.Success();
    }

    private static async Task<bool> IsCompatibleAsync(string backupFilePath, CancellationToken cancellationToken)
    {
        var builder = new SqliteConnectionStringBuilder
        {
            DataSource = backupFilePath,
            Mode = SqliteOpenMode.ReadOnly
        };

        await using var connection = new SqliteConnection(builder.ConnectionString);
        await connection.OpenAsync(cancellationToken);

        var hasMigrationTable = await connection.ExecuteScalarAsync<long>(@"
SELECT COUNT(1)
FROM sqlite_master
WHERE type='table' AND name='schema_migrations';");

        if (hasMigrationTable == 0)
        {
            return false;
        }

        var hasInitialMigration = await connection.ExecuteScalarAsync<long>(
            "SELECT COUNT(1) FROM schema_migrations WHERE id = @Id",
            new { Id = MigrationDefinitions.InitialMigrationId });

        return hasInitialMigration > 0;
    }
}
