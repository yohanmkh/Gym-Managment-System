using Dapper;
using GymAppManager.Application.Contracts;
using GymAppManager.Application.DTOs;
using GymAppManager.Domain.Enums;
using GymAppManager.Hardware.Abstractions.Contracts;
using GymAppManager.Infrastructure.Data;

namespace GymAppManager.Infrastructure.Services;

public sealed class AccessControlService : IAccessControlService
{
    private readonly ISqliteConnectionFactory _connectionFactory;
    private readonly ISettingsService _settingsService;
    private readonly ITurnstileController? _turnstileController;
    private readonly IClock _clock;

    public AccessControlService(
        ISqliteConnectionFactory connectionFactory,
        ISettingsService settingsService,
        IClock clock,
        ITurnstileController? turnstileController = null)
    {
        _connectionFactory = connectionFactory;
        _settingsService = settingsService;
        _clock = clock;
        _turnstileController = turnstileController;
    }

    public async Task<AccessDecision> ProcessScanAsync(string uid, int gateId, string direction, CancellationToken cancellationToken = default)
    {
        var now = _clock.UtcNow;
        var rfidEnabled = await _settingsService.GetAsync("rfid_enabled", cancellationToken);
        if (!string.Equals(rfidEnabled, "true", StringComparison.OrdinalIgnoreCase))
        {
            return new AccessDecision(false, "RFID module is deferred in MVP.", null, null, now);
        }

        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        var row = await connection.QuerySingleOrDefaultAsync<CardRow>(@"
SELECT m.id AS MemberId,
       m.first_name AS FirstName,
       m.last_name AS LastName,
       ls.end_date AS LastSubscriptionEndDate
FROM card_assignments ca
JOIN members m ON m.id = ca.member_id
LEFT JOIN (
    SELECT member_id, MAX(end_date) AS end_date
    FROM subscriptions
    GROUP BY member_id
) ls ON ls.member_id = m.id
WHERE ca.uid = @Uid
  AND ca.is_active = 1
  AND m.is_archived = 0;", new { Uid = uid.Trim() });

        if (row is null)
        {
            return new AccessDecision(false, "Unknown card.", null, null, now);
        }

        var expireSoonDays = await _settingsService.GetExpireSoonDaysAsync(cancellationToken);
        var endDate = string.IsNullOrWhiteSpace(row.LastSubscriptionEndDate)
            ? (DateTimeOffset?)null
            : SqlMapping.ParseIso(row.LastSubscriptionEndDate!);

        if (!endDate.HasValue || SqlMapping.ComputeSubscriptionStatus(endDate.Value, expireSoonDays, now) == SubscriptionStatus.Expired)
        {
            return new AccessDecision(false, "Subscription expired.", row.MemberId, $"{row.FirstName} {row.LastName}", now);
        }

        await connection.ExecuteAsync(@"
INSERT INTO attendance(member_id, employee_id, checked_in_at, direction, source, gate_id)
VALUES(@MemberId, 1, @CheckedInAt, @Direction, 'rfid', @GateId)",
            new
            {
                row.MemberId,
                CheckedInAt = SqlMapping.ToIso(now),
                Direction = string.IsNullOrWhiteSpace(direction) ? "entry" : direction,
                GateId = gateId
            });

        if (_turnstileController is not null)
        {
            await _turnstileController.OpenGateAsync(gateId, TimeSpan.FromSeconds(2), cancellationToken);
        }

        return new AccessDecision(true, "Access granted.", row.MemberId, $"{row.FirstName} {row.LastName}", now);
    }

    private sealed record CardRow(long MemberId, string FirstName, string LastName, string? LastSubscriptionEndDate);
}
