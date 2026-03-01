using Dapper;
using GymAppManager.Application.Common;
using GymAppManager.Application.Contracts;
using GymAppManager.Application.DTOs;
using GymAppManager.Infrastructure.Data;

namespace GymAppManager.Infrastructure.Services;

public sealed class SettingsService : ISettingsService
{
    private readonly ISqliteConnectionFactory _connectionFactory;
    private readonly IClock _clock;

    public SettingsService(ISqliteConnectionFactory connectionFactory, IClock clock)
    {
        _connectionFactory = connectionFactory;
        _clock = clock;
    }

    public async Task<IReadOnlyCollection<SettingDto>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        var rows = await connection.QueryAsync<SettingDto>("SELECT key AS Key, value AS Value FROM settings ORDER BY key");
        return rows.ToList();
    }

    public async Task<string?> GetAsync(string key, CancellationToken cancellationToken = default)
    {
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        return await connection.ExecuteScalarAsync<string?>(
            "SELECT value FROM settings WHERE key = @Key",
            new { Key = key });
    }

    public async Task<OperationResult> SetAsync(SaveSettingRequest request, long actorUserId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.Key))
        {
            return OperationResult.Failure("Setting key is required.");
        }

        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        await connection.ExecuteAsync(@"
INSERT INTO settings(key, value, updated_at, updated_by)
VALUES(@Key, @Value, @UpdatedAt, @UpdatedBy)
ON CONFLICT(key) DO UPDATE
SET value = excluded.value,
    updated_at = excluded.updated_at,
    updated_by = excluded.updated_by;",
            new
            {
                Key = request.Key.Trim(),
                Value = request.Value,
                UpdatedAt = SqlMapping.ToIso(_clock.UtcNow),
                UpdatedBy = actorUserId
            });

        return OperationResult.Success();
    }

    public async Task<int> GetExpireSoonDaysAsync(CancellationToken cancellationToken = default)
    {
        var value = await GetAsync("expire_soon_days", cancellationToken);
        return int.TryParse(value, out var days) && days > 0 ? days : 7;
    }
}
