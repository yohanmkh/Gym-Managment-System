using Dapper;
using GymAppManager.Application.Contracts;
using GymAppManager.Infrastructure.Data;
using GymAppManager.Infrastructure.Services;

namespace GymAppManager.Infrastructure.Reporting;

public sealed class ReportService : IReportService
{
    private readonly ISqliteConnectionFactory _connectionFactory;

    public ReportService(ISqliteConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    public async Task<string> BuildSubscriptionSummaryAsync(DateTimeOffset fromUtc, DateTimeOffset toUtc, CancellationToken cancellationToken = default)
    {
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);

        var row = await connection.QuerySingleAsync<SummaryRow>(@"
SELECT COUNT(1) AS Count,
       COALESCE(SUM(collected_price), 0) AS Revenue
FROM subscriptions
WHERE created_at >= @FromUtc
  AND created_at <= @ToUtc;",
            new
            {
                FromUtc = SqlMapping.ToIso(fromUtc),
                ToUtc = SqlMapping.ToIso(toUtc)
            });

        return $"Subscriptions sold: {row.Count}, Revenue: {row.Revenue:F2}";
    }

    private sealed record SummaryRow(long Count, decimal Revenue);
}
