using GymAppManager.Application.Common;
using GymAppManager.Application.DTOs;

namespace GymAppManager.Application.Contracts;

public interface ISalesService
{
    Task<OperationResult<SaleDto>> CreateSaleAsync(CreateSaleRequest request, CancellationToken cancellationToken = default);
    Task<IReadOnlyCollection<SaleDto>> ListAsync(DateTimeOffset? fromUtc, DateTimeOffset? toUtc, CancellationToken cancellationToken = default);
}
