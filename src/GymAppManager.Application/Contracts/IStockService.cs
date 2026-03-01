using GymAppManager.Application.Common;
using GymAppManager.Application.DTOs;

namespace GymAppManager.Application.Contracts;

public interface IStockService
{
    Task<OperationResult<StockMovementDto>> StockInAsync(StockInRequest request, CancellationToken cancellationToken = default);
    Task<IReadOnlyCollection<StockMovementDto>> ListMovementsAsync(DateTimeOffset? fromUtc, DateTimeOffset? toUtc, CancellationToken cancellationToken = default);
}
