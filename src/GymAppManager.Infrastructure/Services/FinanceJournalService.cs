using Dapper;
using GymAppManager.Application.Contracts;
using GymAppManager.Application.DTOs;
using GymAppManager.Infrastructure.Data;

namespace GymAppManager.Infrastructure.Services;

public sealed class FinanceJournalService : IFinanceJournalService
{
    private readonly ISqliteConnectionFactory _connectionFactory;

    public FinanceJournalService(ISqliteConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    public async Task<IReadOnlyCollection<CashJournalEntryDto>> ListAsync(CashJournalFilter filter, CancellationToken cancellationToken = default)
    {
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        var rows = await connection.QueryAsync<JournalRow>(@"
SELECT id AS Id,
       entry_type AS EntryType,
       CAST(amount AS REAL) AS Amount,
       reference_type AS ReferenceType,
       reference_id AS ReferenceId,
       employee_id AS EmployeeId,
       created_at AS CreatedAt
FROM cash_journal
WHERE (@FromUtc IS NULL OR created_at >= @FromUtc)
  AND (@ToUtc IS NULL OR created_at <= @ToUtc)
  AND (@EntryType IS NULL OR entry_type = @EntryType)
ORDER BY created_at DESC;",
            new
            {
                FromUtc = filter.FromUtc.HasValue ? SqlMapping.ToIso(filter.FromUtc.Value) : null,
                ToUtc = filter.ToUtc.HasValue ? SqlMapping.ToIso(filter.ToUtc.Value) : null,
                EntryType = string.IsNullOrWhiteSpace(filter.EntryType) ? null : filter.EntryType
            });

        return rows.Select(row => new CashJournalEntryDto(
            row.Id,
            row.EntryType,
            (decimal)row.Amount,
            row.ReferenceType,
            row.ReferenceId,
            row.EmployeeId,
            SqlMapping.ParseIso(row.CreatedAt))).ToList();
    }

    private sealed record JournalRow(long Id, string EntryType, double Amount, string ReferenceType, long ReferenceId, long EmployeeId, string CreatedAt);
}
