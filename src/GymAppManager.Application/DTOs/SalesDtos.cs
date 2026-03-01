namespace GymAppManager.Application.DTOs;

public sealed record SaleItemRequest(long ProductId, int Quantity);

public sealed record CreateSaleRequest(
    IReadOnlyCollection<SaleItemRequest> Items,
    long EmployeeId,
    string? Note);

public sealed record SaleItemDto(
    long Id,
    long ProductId,
    string ProductName,
    int Quantity,
    decimal UnitPrice,
    decimal LineTotal);

public sealed record SaleDto(
    long Id,
    decimal TotalAmount,
    long EmployeeId,
    string? Note,
    DateTimeOffset CreatedAt,
    IReadOnlyCollection<SaleItemDto> Items);
