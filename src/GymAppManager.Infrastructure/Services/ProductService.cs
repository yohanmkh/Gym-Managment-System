using Dapper;
using GymAppManager.Application.Common;
using GymAppManager.Application.Contracts;
using GymAppManager.Application.DTOs;
using GymAppManager.Infrastructure.Data;

namespace GymAppManager.Infrastructure.Services;

public sealed class ProductService : IProductService
{
    private readonly ISqliteConnectionFactory _connectionFactory;
    private readonly IClock _clock;

    public ProductService(ISqliteConnectionFactory connectionFactory, IClock clock)
    {
        _connectionFactory = connectionFactory;
        _clock = clock;
    }

    public async Task<IReadOnlyCollection<ProductCategoryDto>> ListCategoriesAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        var rows = await connection.QueryAsync<CategoryRow>(@"
SELECT id AS Id,
       name AS Name,
       is_active AS IsActive,
       created_at AS CreatedAt,
       updated_at AS UpdatedAt
FROM product_categories
ORDER BY id DESC;");

        return rows.Select(row => new ProductCategoryDto(
            row.Id,
            row.Name,
            row.IsActive == 1,
            SqlMapping.ParseIso(row.CreatedAt),
            SqlMapping.ParseIso(row.UpdatedAt))).ToList();
    }

    public async Task<OperationResult<ProductCategoryDto>> SaveCategoryAsync(SaveProductCategoryRequest request, long actorUserId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
        {
            return OperationResult<ProductCategoryDto>.Failure("Category name is required.");
        }

        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        var now = _clock.UtcNow;

        if (request.Id is null)
        {
            var id = await connection.ExecuteScalarAsync<long>(@"
INSERT INTO product_categories(name, is_active, created_at, updated_at)
VALUES(@Name, @IsActive, @Now, @Now)
RETURNING id;",
                new
                {
                    request.Name,
                    IsActive = request.IsActive ? 1 : 0,
                    Now = SqlMapping.ToIso(now)
                });

            await InsertAuditAsync(connection, actorUserId, "products", "category_create", $"Category #{id} created");
            return OperationResult<ProductCategoryDto>.Success(new ProductCategoryDto(id, request.Name, request.IsActive, now, now));
        }

        var affected = await connection.ExecuteAsync(@"
UPDATE product_categories
SET name = @Name,
    is_active = @IsActive,
    updated_at = @Now
WHERE id = @Id;",
            new
            {
                Id = request.Id.Value,
                request.Name,
                IsActive = request.IsActive ? 1 : 0,
                Now = SqlMapping.ToIso(now)
            });

        if (affected == 0)
        {
            return OperationResult<ProductCategoryDto>.Failure("Category not found.");
        }

        await InsertAuditAsync(connection, actorUserId, "products", "category_update", $"Category #{request.Id.Value} updated");
        return OperationResult<ProductCategoryDto>.Success(new ProductCategoryDto(request.Id.Value, request.Name, request.IsActive, now, now));
    }

    public async Task<IReadOnlyCollection<ProductDto>> ListProductsAsync(bool includeArchived, CancellationToken cancellationToken = default)
    {
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        var rows = await connection.QueryAsync<ProductRow>(@"
SELECT p.id AS Id,
       p.name AS Name,
       p.category_id AS CategoryId,
       c.name AS CategoryName,
       p.purchase_price AS PurchasePrice,
       p.sale_price AS SalePrice,
       p.quantity AS Quantity,
       p.alert_threshold AS AlertThreshold,
       p.is_archived AS IsArchived,
       p.created_at AS CreatedAt,
       p.updated_at AS UpdatedAt
FROM products p
JOIN product_categories c ON c.id = p.category_id
WHERE (@IncludeArchived = 1 OR p.is_archived = 0)
ORDER BY p.id DESC;",
            new { IncludeArchived = includeArchived ? 1 : 0 });

        return rows.Select(row => new ProductDto(
            row.Id,
            row.Name,
            row.CategoryId,
            row.CategoryName,
            (decimal)row.PurchasePrice,
            (decimal)row.SalePrice,
            (int)row.Quantity,
            (int)row.AlertThreshold,
            row.IsArchived == 1,
            SqlMapping.ParseIso(row.CreatedAt),
            SqlMapping.ParseIso(row.UpdatedAt))).ToList();
    }

    public async Task<OperationResult<ProductDto>> SaveProductAsync(SaveProductRequest request, long actorUserId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.Name) || request.PurchasePrice < 0 || request.SalePrice < 0 || request.AlertThreshold < 0)
        {
            return OperationResult<ProductDto>.Failure("Invalid product data.");
        }

        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        var now = _clock.UtcNow;

        if (request.Id is null)
        {
            var id = await connection.ExecuteScalarAsync<long>(@"
INSERT INTO products(name, category_id, purchase_price, sale_price, quantity, alert_threshold, is_archived, created_at, updated_at)
VALUES(@Name, @CategoryId, @PurchasePrice, @SalePrice, 0, @AlertThreshold, @IsArchived, @Now, @Now)
RETURNING id;",
                new
                {
                    request.Name,
                    request.CategoryId,
                    request.PurchasePrice,
                    request.SalePrice,
                    request.AlertThreshold,
                    IsArchived = request.IsArchived ? 1 : 0,
                    Now = SqlMapping.ToIso(now)
                });

            await InsertAuditAsync(connection, actorUserId, "products", "create", $"Product #{id} created");
            return OperationResult<ProductDto>.Success(new ProductDto(
                id,
                request.Name,
                request.CategoryId,
                string.Empty,
                request.PurchasePrice,
                request.SalePrice,
                0,
                request.AlertThreshold,
                request.IsArchived,
                now,
                now));
        }

        var affected = await connection.ExecuteAsync(@"
UPDATE products
SET name = @Name,
    category_id = @CategoryId,
    purchase_price = @PurchasePrice,
    sale_price = @SalePrice,
    alert_threshold = @AlertThreshold,
    is_archived = @IsArchived,
    updated_at = @Now
WHERE id = @Id;",
            new
            {
                Id = request.Id.Value,
                request.Name,
                request.CategoryId,
                request.PurchasePrice,
                request.SalePrice,
                request.AlertThreshold,
                IsArchived = request.IsArchived ? 1 : 0,
                Now = SqlMapping.ToIso(now)
            });

        if (affected == 0)
        {
            return OperationResult<ProductDto>.Failure("Product not found.");
        }

        await InsertAuditAsync(connection, actorUserId, "products", "update", $"Product #{request.Id.Value} updated");
        var product = (await ListProductsAsync(true, cancellationToken)).First(x => x.Id == request.Id.Value);
        return OperationResult<ProductDto>.Success(product);
    }

    private async Task InsertAuditAsync(
        Microsoft.Data.Sqlite.SqliteConnection connection,
        long actorUserId,
        string area,
        string action,
        string details)
    {
        await connection.ExecuteAsync(@"
INSERT INTO app_audit_log(actor_user_id, area, action, details, created_at)
VALUES(@ActorUserId, @Area, @Action, @Details, @CreatedAt)",
            new
            {
                ActorUserId = actorUserId,
                Area = area,
                Action = action,
                Details = details,
                CreatedAt = SqlMapping.ToIso(_clock.UtcNow)
            });
    }

    private sealed record CategoryRow(long Id, string Name, long IsActive, string CreatedAt, string UpdatedAt);

    private sealed record ProductRow(
        long Id,
        string Name,
        long CategoryId,
        string CategoryName,
        double PurchasePrice,
        double SalePrice,
        long Quantity,
        long AlertThreshold,
        long IsArchived,
        string CreatedAt,
        string UpdatedAt);
}
