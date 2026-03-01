using GymAppManager.Application.Common;
using GymAppManager.Application.DTOs;
using GymAppManager.Domain.Enums;

namespace GymAppManager.Application.Contracts;

public interface IUserService
{
    Task<IReadOnlyCollection<UserDto>> ListAsync(CancellationToken cancellationToken = default);
    Task<OperationResult<UserDto>> CreateAsync(CreateUserRequest request, long actorUserId, CancellationToken cancellationToken = default);
    Task<OperationResult> UpdateAsync(UpdateUserRequest request, long actorUserId, CancellationToken cancellationToken = default);
    Task<OperationResult> ChangePasswordAsync(ChangePasswordRequest request, long actorUserId, CancellationToken cancellationToken = default);
    Task<OperationResult> SetStatusAsync(long userId, AccountStatus status, long actorUserId, CancellationToken cancellationToken = default);
}
