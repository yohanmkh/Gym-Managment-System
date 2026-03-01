using Dapper;
using GymAppManager.Application.Contracts;
using GymAppManager.Application.DTOs;
using GymAppManager.Domain.Enums;
using GymAppManager.Infrastructure.Data;

namespace GymAppManager.Infrastructure.Services;

public sealed class DashboardService : IDashboardService
{
    private readonly ISqliteConnectionFactory _connectionFactory;
    private readonly ISettingsService _settingsService;
    private readonly IClock _clock;

    public DashboardService(
        ISqliteConnectionFactory connectionFactory,
        ISettingsService settingsService,
        IClock clock)
    {
        _connectionFactory = connectionFactory;
        _settingsService = settingsService;
        _clock = clock;
    }

    public async Task<DashboardSnapshotDto> GetSnapshotAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        var expireSoonDays = await _settingsService.GetExpireSoonDaysAsync(cancellationToken);
        var now = _clock.UtcNow;

        var memberRows = await connection.QueryAsync<MemberStatusRow>(@"
SELECT m.id AS MemberId,
       ls.end_date AS LastSubscriptionEndDate
FROM members m
LEFT JOIN (
    SELECT member_id, MAX(end_date) AS end_date
    FROM subscriptions
    GROUP BY member_id
) ls ON ls.member_id = m.id
WHERE m.is_archived = 0;");

        var active = 0;
        var expiringSoon = 0;
        var expired = 0;

        foreach (var row in memberRows)
        {
            if (string.IsNullOrWhiteSpace(row.LastSubscriptionEndDate))
            {
                expired++;
                continue;
            }

            var endDate = SqlMapping.ParseIso(row.LastSubscriptionEndDate!);
            var status = SqlMapping.ComputeSubscriptionStatus(endDate, expireSoonDays, now);
            switch (status)
            {
                case SubscriptionStatus.Active:
                    active++;
                    break;
                case SubscriptionStatus.ExpiringSoon:
                    expiringSoon++;
                    break;
                default:
                    expired++;
                    break;
            }
        }

        var todayRevenue = await connection.ExecuteScalarAsync<decimal>(@"
SELECT COALESCE(SUM(amount), 0)
FROM payments
WHERE type IN (0, 1)
  AND date(created_at) = date(@Today);",
            new { Today = SqlMapping.ToIso(now) });

        var currentMonthExpenses = await connection.ExecuteScalarAsync<decimal>(@"
SELECT COALESCE(SUM(amount), 0)
FROM expenses
WHERE strftime('%Y-%m', created_at) = strftime('%Y-%m', @Now);",
            new { Now = SqlMapping.ToIso(now) });

        var lowStockProducts = (await connection.QueryAsync<string>(@"
SELECT name
FROM products
WHERE is_archived = 0
  AND quantity <= alert_threshold
ORDER BY quantity ASC, name ASC;"))
            .ToList();

        var startDate = now.Date.AddDays(-29);
        var cashRows = (await connection.QueryAsync<CashRow>(@"
SELECT date(created_at) AS Day,
       COALESCE(SUM(CASE WHEN entry_type = 'IN' THEN amount ELSE 0 END), 0) AS Revenue,
       COALESCE(SUM(CASE WHEN entry_type = 'OUT' THEN -amount ELSE 0 END), 0) AS Expense
FROM cash_journal
WHERE created_at >= @FromDate
GROUP BY date(created_at);",
            new { FromDate = SqlMapping.ToIso(startDate) })).ToList();

        var byDay = cashRows.ToDictionary(row => DateTime.Parse(row.Day).Date, row => row);
        var points = new List<DashboardCashPointDto>(30);
        for (var i = 0; i < 30; i++)
        {
            var day = startDate.AddDays(i).Date;
            if (byDay.TryGetValue(day, out var row))
            {
                points.Add(new DashboardCashPointDto(day, row.Revenue, row.Expense));
            }
            else
            {
                points.Add(new DashboardCashPointDto(day, 0, 0));
            }
        }

        return new DashboardSnapshotDto(
            active,
            expiringSoon,
            expired,
            todayRevenue,
            currentMonthExpenses,
            lowStockProducts,
            points);
    }

    private sealed record MemberStatusRow(long MemberId, string? LastSubscriptionEndDate);

    private sealed record CashRow(string Day, decimal Revenue, decimal Expense);
}
