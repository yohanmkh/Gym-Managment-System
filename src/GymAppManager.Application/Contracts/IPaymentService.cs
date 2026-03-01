using GymAppManager.Application.DTOs;

namespace GymAppManager.Application.Contracts;

public interface IPaymentService
{
    Task<IReadOnlyCollection<PaymentDto>> ListAsync(DateTimeOffset? fromUtc, DateTimeOffset? toUtc, CancellationToken cancellationToken = default);
}
