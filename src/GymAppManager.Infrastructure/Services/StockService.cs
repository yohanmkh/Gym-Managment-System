using Dapper;
using GymAppManager.Application.Common;
using GymAppManager.Application.Contracts;
using GymAppManager.Application.DTOs;
using GymAppManager.Domain.Enums;
using GymAppManager.Infrastructure.Data;

namespace GymAppManager.Infrastructure.Services;

public sealed class StockService : IStockService
{
    private readonly ISqliteConnectionFactory _connectionFactory;
    private readonly IClock _clock;

    public StockService(ISqliteConnectionFactory connectionFactory, IClock clock)
    {
        _connectionFactory = connectionFactory;
        _clock = clock;
    }

    public async Task<OperationResult<StockMovementDto>> StockInAsync(StockInRequest request, CancellationToken cancellationToken = default)
    {
        if (request.Quantity <= 0)
        {
            return OperationResult<StockMovementDto>.Failure("Quantity must be greater than zero.");
        }

        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        var product = await connection.QuerySingleOrDefaultAsync<ProductLookupRow>(
            "SELECT id AS Id, name AS Name FROM products WHERE id = @Id AND is_archived = 0",
            new { Id = request.ProductId });

        if (product is null)
        {
            return OperationResult<StockMovementDto>.Failure("Product not found.");
        }

        var now = _clock.UtcNow;
        await using var tx = await connection.BeginTransactionAsync(cancellationToken);
        try
        {
            await connection.ExecuteAsync(
                "UPDATE products SET quantity = quantity + @Qty, updated_at = @Now WHERE id = @ProductId",
                new { Qty = request.Quantity, Now = SqlMapping.ToIso(now), ProductId = request.ProductId }, tx);

            var movementId = await connection.ExecuteScalarAsync<long>(@"
INSERT INTO stock_movements(product_id, movement_type, quantity, note, employee_id, created_at)
VALUES(@ProductId, @MovementType, @Quantity, @Note, @EmployeeId, @CreatedAt)
RETURNING id;",
                new
                {
                    ProductId = request.ProductId,
                    MovementType = (int)StockMovementType.StockIn,
                    request.Quantity,
                    request.Note,
                    request.EmployeeId,
                    CreatedAt = SqlMapping.ToIso(now)
                }, tx);

            await connection.ExecuteAsync(@"
INSERT INTO app_audit_log(actor_user_id, area, action, details, created_at)
VALUES(@ActorUserId, @Area, @Action, @Details, @CreatedAt)",
                new
                {
                    ActorUserId = request.EmployeeId,
                    Area = "stock",
                    Action = "stock_in",
                    Details = $"Product #{request.ProductId} +{request.Quantity}",
                    CreatedAt = SqlMapping.ToIso(now)
                }, tx);

            await tx.CommitAsync(cancellationToken);

            var dto = new StockMovementDto(
                movementId,
                request.ProductId,
                product.Name,
                StockMovementType.StockIn,
                request.Quantity,
                request.Note,
                request.EmployeeId,
                now);

            return OperationResult<StockMovementDto>.Success(dto);
        }
        catch
        {
            await tx.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public async Task<IReadOnlyCollection<StockMovementDto>> ListMovementsAsync(DateTimeOffset? fromUtc, DateTimeOffset? toUtc, CancellationToken cancellationToken = default)
    {
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);

        var rows = await connection.QueryAsync<StockMovementRow>(@"
SELECT sm.id AS Id,
       sm.product_id AS ProductId,
       p.name AS ProductName,
       sm.movement_type AS MovementType,
       sm.quantity AS Quantity,
       sm.note AS Note,
       sm.employee_id AS EmployeeId,
       sm.created_at AS CreatedAt
FROM stock_movements sm
JOIN products p ON p.id = sm.product_id
WHERE (@FromUtc IS NULL OR sm.created_at >= @FromUtc)
  AND (@ToUtc IS NULL OR sm.created_at <= @ToUtc)
ORDER BY sm.created_at DESC;",
            new
            {
                FromUtc = fromUtc.HasValue ? SqlMapping.ToIso(fromUtc.Value) : null,
                ToUtc = toUtc.HasValue ? SqlMapping.ToIso(toUtc.Value) : null
            });

        return rows.Select(row => new StockMovementDto(
            row.Id,
            row.ProductId,
            row.ProductName,
            (StockMovementType)row.MovementType,
            row.Quantity,
            row.Note,
            row.EmployeeId,
            SqlMapping.ParseIso(row.CreatedAt))).ToList();
    }

    private sealed record ProductLookupRow(long Id, string Name);

    private sealed record StockMovementRow(
        long Id,
        long ProductId,
        string ProductName,
        int MovementType,
        int Quantity,
        string? Note,
        long EmployeeId,
        string CreatedAt);
}
