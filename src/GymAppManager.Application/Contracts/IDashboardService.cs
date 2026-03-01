using GymAppManager.Application.DTOs;

namespace GymAppManager.Application.Contracts;

public interface IDashboardService
{
    Task<DashboardSnapshotDto> GetSnapshotAsync(CancellationToken cancellationToken = default);
}
