using GymAppManager.Application.Common;
using GymAppManager.Application.DTOs;

namespace GymAppManager.Application.Contracts;

public interface ISubscriptionService
{
    Task<IReadOnlyCollection<SubscriptionTypeDto>> ListTypesAsync(CancellationToken cancellationToken = default);
    Task<OperationResult<SubscriptionTypeDto>> SaveTypeAsync(SaveSubscriptionTypeRequest request, long actorUserId, CancellationToken cancellationToken = default);
    Task<IReadOnlyCollection<SubscriptionDto>> ListByMemberAsync(long memberId, CancellationToken cancellationToken = default);
    Task<OperationResult<SubscriptionDto>> CreateAsync(CreateSubscriptionRequest request, CancellationToken cancellationToken = default);
    Task<OperationResult<SubscriptionDto>> RenewAsync(RenewSubscriptionRequest request, CancellationToken cancellationToken = default);
}
