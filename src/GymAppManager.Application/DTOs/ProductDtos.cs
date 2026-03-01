using GymAppManager.Domain.Enums;

namespace GymAppManager.Application.DTOs;

public sealed record ProductCategoryDto(long Id, string Name, bool IsActive, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt);

public sealed record SaveProductCategoryRequest(long? Id, string Name, bool IsActive);

public sealed record ProductDto(
    long Id,
    string Name,
    long CategoryId,
    string CategoryName,
    decimal PurchasePrice,
    decimal SalePrice,
    int Quantity,
    int AlertThreshold,
    bool IsArchived,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

public sealed record SaveProductRequest(
    long? Id,
    string Name,
    long CategoryId,
    decimal PurchasePrice,
    decimal SalePrice,
    int AlertThreshold,
    bool IsArchived);

public sealed record StockInRequest(long ProductId, int Quantity, long EmployeeId, string? Note);

public sealed record StockMovementDto(
    long Id,
    long ProductId,
    string ProductName,
    StockMovementType MovementType,
    int Quantity,
    string? Note,
    long EmployeeId,
    DateTimeOffset CreatedAt);
