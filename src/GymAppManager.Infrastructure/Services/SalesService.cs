using Dapper;
using FluentValidation;
using GymAppManager.Application.Common;
using GymAppManager.Application.Contracts;
using GymAppManager.Application.DTOs;
using GymAppManager.Application.Validation;
using GymAppManager.Domain.Enums;
using GymAppManager.Infrastructure.Data;

namespace GymAppManager.Infrastructure.Services;

public sealed class SalesService : ISalesService
{
    private readonly ISqliteConnectionFactory _connectionFactory;
    private readonly IClock _clock;
    private readonly IValidator<CreateSaleRequest> _validator;

    public SalesService(ISqliteConnectionFactory connectionFactory, IClock clock)
    {
        _connectionFactory = connectionFactory;
        _clock = clock;
        _validator = new CreateSaleRequestValidator();
    }

    public async Task<OperationResult<SaleDto>> CreateSaleAsync(CreateSaleRequest request, CancellationToken cancellationToken = default)
    {
        var validation = await _validator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            return OperationResult<SaleDto>.Failure(validation.Errors[0].ErrorMessage);
        }

        var mergedItems = request.Items
            .GroupBy(i => i.ProductId)
            .Select(g => new { ProductId = g.Key, Quantity = g.Sum(i => i.Quantity) })
            .ToList();

        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        await using var tx = await connection.BeginTransactionAsync(cancellationToken);
        try
        {
            var productIds = mergedItems.Select(i => i.ProductId).ToArray();
            var products = (await connection.QueryAsync<ProductRow>(@"
SELECT id AS Id,
       name AS Name,
       sale_price AS SalePrice,
       quantity AS Quantity,
       is_archived AS IsArchived
FROM products
WHERE id IN @Ids;", new { Ids = productIds }, tx)).ToList();

            if (products.Count != productIds.Length)
            {
                await tx.RollbackAsync(cancellationToken);
                return OperationResult<SaleDto>.Failure("One or more products do not exist.");
            }

            var priceById = products.ToDictionary(p => p.Id);
            decimal total = 0;
            var lineRows = new List<(long ProductId, string ProductName, int Quantity, decimal UnitPrice, decimal LineTotal)>();
            foreach (var item in mergedItems)
            {
                var product = priceById[item.ProductId];
                if (product.IsArchived == 1)
                {
                    await tx.RollbackAsync(cancellationToken);
                    return OperationResult<SaleDto>.Failure($"Product '{product.Name}' is archived.");
                }

                if (product.Quantity < item.Quantity)
                {
                    await tx.RollbackAsync(cancellationToken);
                    return OperationResult<SaleDto>.Failure($"Insufficient stock for '{product.Name}'.");
                }

                var unitPrice = (decimal)product.SalePrice;
                var lineTotal = unitPrice * item.Quantity;
                total += lineTotal;
                lineRows.Add((item.ProductId, product.Name, item.Quantity, unitPrice, lineTotal));
            }

            var now = _clock.UtcNow;
            var saleId = await connection.ExecuteScalarAsync<long>(@"
INSERT INTO sales(total_amount, note, employee_id, created_at)
VALUES(@TotalAmount, @Note, @EmployeeId, @CreatedAt)
RETURNING id;",
                new
                {
                    TotalAmount = total,
                    request.Note,
                    request.EmployeeId,
                    CreatedAt = SqlMapping.ToIso(now)
                }, tx);

            var itemDtos = new List<SaleItemDto>();
            foreach (var line in lineRows)
            {
                var saleItemId = await connection.ExecuteScalarAsync<long>(@"
INSERT INTO sale_items(sale_id, product_id, quantity, unit_price, line_total)
VALUES(@SaleId, @ProductId, @Quantity, @UnitPrice, @LineTotal)
RETURNING id;",
                    new
                    {
                        SaleId = saleId,
                        line.ProductId,
                        line.Quantity,
                        line.UnitPrice,
                        line.LineTotal
                    }, tx);

                await connection.ExecuteAsync(
                    "UPDATE products SET quantity = quantity - @Quantity, updated_at = @Now WHERE id = @ProductId",
                    new { line.Quantity, line.ProductId, Now = SqlMapping.ToIso(now) }, tx);

                await connection.ExecuteAsync(@"
INSERT INTO stock_movements(product_id, movement_type, quantity, note, employee_id, created_at)
VALUES(@ProductId, @MovementType, @Quantity, @Note, @EmployeeId, @CreatedAt);",
                    new
                    {
                        line.ProductId,
                        MovementType = (int)StockMovementType.SaleOut,
                        line.Quantity,
                        Note = $"Sale #{saleId}",
                        request.EmployeeId,
                        CreatedAt = SqlMapping.ToIso(now)
                    }, tx);

                itemDtos.Add(new SaleItemDto(
                    saleItemId,
                    line.ProductId,
                    line.ProductName,
                    line.Quantity,
                    line.UnitPrice,
                    line.LineTotal));
            }

            var paymentId = await connection.ExecuteScalarAsync<long>(@"
INSERT INTO payments(type, amount, employee_id, member_id, sale_id, reference, created_at)
VALUES(@Type, @Amount, @EmployeeId, NULL, @SaleId, @Reference, @CreatedAt)
RETURNING id;",
                new
                {
                    Type = (int)PaymentType.Product,
                    Amount = total,
                    request.EmployeeId,
                    SaleId = saleId,
                    Reference = $"Sale:{saleId}",
                    CreatedAt = SqlMapping.ToIso(now)
                }, tx);

            await connection.ExecuteAsync(@"
INSERT INTO cash_journal(entry_type, amount, reference_type, reference_id, employee_id, created_at)
VALUES(@EntryType, @Amount, @ReferenceType, @ReferenceId, @EmployeeId, @CreatedAt);",
                new
                {
                    EntryType = "IN",
                    Amount = total,
                    ReferenceType = "product_sale",
                    ReferenceId = paymentId,
                    request.EmployeeId,
                    CreatedAt = SqlMapping.ToIso(now)
                }, tx);

            await connection.ExecuteAsync(@"
INSERT INTO app_audit_log(actor_user_id, area, action, details, created_at)
VALUES(@ActorUserId, @Area, @Action, @Details, @CreatedAt);",
                new
                {
                    ActorUserId = request.EmployeeId,
                    Area = "sales",
                    Action = "create",
                    Details = $"Sale #{saleId}",
                    CreatedAt = SqlMapping.ToIso(now)
                }, tx);

            await tx.CommitAsync(cancellationToken);

            return OperationResult<SaleDto>.Success(new SaleDto(
                saleId,
                total,
                request.EmployeeId,
                request.Note,
                now,
                itemDtos));
        }
        catch
        {
            await tx.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public async Task<IReadOnlyCollection<SaleDto>> ListAsync(DateTimeOffset? fromUtc, DateTimeOffset? toUtc, CancellationToken cancellationToken = default)
    {
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        var sales = (await connection.QueryAsync<SaleRow>(@"
SELECT id AS Id,
       total_amount AS TotalAmount,
       employee_id AS EmployeeId,
       note AS Note,
       created_at AS CreatedAt
FROM sales
WHERE (@FromUtc IS NULL OR created_at >= @FromUtc)
  AND (@ToUtc IS NULL OR created_at <= @ToUtc)
ORDER BY created_at DESC;",
            new
            {
                FromUtc = fromUtc.HasValue ? SqlMapping.ToIso(fromUtc.Value) : null,
                ToUtc = toUtc.HasValue ? SqlMapping.ToIso(toUtc.Value) : null
            })).ToList();

        if (sales.Count == 0)
        {
            return [];
        }

        var saleIds = sales.Select(s => s.Id).ToArray();
        var items = (await connection.QueryAsync<SaleItemRow>(@"
SELECT si.id AS Id,
       si.sale_id AS SaleId,
       si.product_id AS ProductId,
       p.name AS ProductName,
       si.quantity AS Quantity,
       si.unit_price AS UnitPrice,
       si.line_total AS LineTotal
FROM sale_items si
JOIN products p ON p.id = si.product_id
WHERE si.sale_id IN @SaleIds
ORDER BY si.id;", new { SaleIds = saleIds })).ToList();

        var itemsBySale = items.GroupBy(i => i.SaleId).ToDictionary(
            g => g.Key,
            g => (IReadOnlyCollection<SaleItemDto>)g.Select(x => new SaleItemDto(
                x.Id,
                x.ProductId,
                x.ProductName,
                (int)x.Quantity,
                (decimal)x.UnitPrice,
                (decimal)x.LineTotal)).ToList());

        return sales.Select(sale => new SaleDto(
            sale.Id,
            (decimal)sale.TotalAmount,
            sale.EmployeeId,
            sale.Note,
            SqlMapping.ParseIso(sale.CreatedAt),
            itemsBySale.TryGetValue(sale.Id, out var saleItems) ? saleItems : [])).ToList();
    }

    private sealed record ProductRow(long Id, string Name, double SalePrice, long Quantity, long IsArchived);

    private sealed record SaleRow(long Id, double TotalAmount, long EmployeeId, string? Note, string CreatedAt);

    private sealed record SaleItemRow(long Id, long SaleId, long ProductId, string ProductName, long Quantity, double UnitPrice, double LineTotal);
}
