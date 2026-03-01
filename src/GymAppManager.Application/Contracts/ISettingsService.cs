using GymAppManager.Application.Common;
using GymAppManager.Application.DTOs;

namespace GymAppManager.Application.Contracts;

public interface ISettingsService
{
    Task<IReadOnlyCollection<SettingDto>> GetAllAsync(CancellationToken cancellationToken = default);
    Task<string?> GetAsync(string key, CancellationToken cancellationToken = default);
    Task<OperationResult> SetAsync(SaveSettingRequest request, long actorUserId, CancellationToken cancellationToken = default);
    Task<int> GetExpireSoonDaysAsync(CancellationToken cancellationToken = default);
}
