using Dapper;
using GymAppManager.Application.Contracts;
using GymAppManager.Application.DTOs;
using GymAppManager.Domain.Enums;
using GymAppManager.Infrastructure.Data;

namespace GymAppManager.Infrastructure.Services;

public sealed class PaymentService : IPaymentService
{
    private readonly ISqliteConnectionFactory _connectionFactory;

    public PaymentService(ISqliteConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    public async Task<IReadOnlyCollection<PaymentDto>> ListAsync(DateTimeOffset? fromUtc, DateTimeOffset? toUtc, CancellationToken cancellationToken = default)
    {
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        var rows = await connection.QueryAsync<PaymentRow>(@"
SELECT id AS Id,
       CAST(type AS INTEGER) AS Type,
       CAST(amount AS REAL) AS Amount,
       employee_id AS EmployeeId,
       COALESCE(member_id, 0) AS MemberId,
       COALESCE(sale_id, 0) AS SaleId,
       COALESCE(reference, '') AS Reference,
       created_at AS CreatedAt
FROM payments
WHERE (@FromUtc IS NULL OR created_at >= @FromUtc)
  AND (@ToUtc IS NULL OR created_at <= @ToUtc)
ORDER BY created_at DESC;",
            new
            {
                FromUtc = fromUtc.HasValue ? SqlMapping.ToIso(fromUtc.Value) : null,
                ToUtc = toUtc.HasValue ? SqlMapping.ToIso(toUtc.Value) : null
            });

        return rows.Select(row => new PaymentDto(
            row.Id,
            (PaymentType)row.Type,
            (decimal)row.Amount,
            row.EmployeeId,
            row.MemberId == 0 ? null : row.MemberId,
            row.SaleId == 0 ? null : row.SaleId,
            string.IsNullOrWhiteSpace(row.Reference) ? null : row.Reference,
            SqlMapping.ParseIso(row.CreatedAt))).ToList();
    }

    private sealed record PaymentRow(long Id, long Type, double Amount, long EmployeeId, long MemberId, long SaleId, string Reference, string CreatedAt);
}
