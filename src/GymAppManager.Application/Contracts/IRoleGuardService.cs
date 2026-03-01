using GymAppManager.Domain.Enums;

namespace GymAppManager.Application.Contracts;

public interface IRoleGuardService
{
    bool HasPermission(UserRole role, string permission);
    IReadOnlyCollection<string> GetPermissions(UserRole role);
}
