using GymAppManager.Application.Common;
using GymAppManager.Application.DTOs;

namespace GymAppManager.Application.Contracts;

public interface IAuthService
{
    Task<OperationResult<AuthResponse>> LoginAsync(LoginRequest request, CancellationToken cancellationToken = default);
    Task LogoutAsync(string sessionToken, CancellationToken cancellationToken = default);
    Task<UserSessionDto?> GetSessionAsync(string sessionToken, CancellationToken cancellationToken = default);
}
