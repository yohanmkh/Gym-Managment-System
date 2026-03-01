using GymAppManager.Application.DTOs;

namespace GymAppManager.Application.Contracts;

public interface IAccessControlService
{
    Task<AccessDecision> ProcessScanAsync(string uid, int gateId, string direction, CancellationToken cancellationToken = default);
}
