using GymAppManager.Application.Contracts;
using GymAppManager.Domain.Enums;
using GymAppManager.Domain.Security;

namespace GymAppManager.Infrastructure.Services;

public sealed class RoleGuardService : IRoleGuardService
{
    private static readonly IReadOnlyDictionary<UserRole, IReadOnlyCollection<string>> PermissionsByRole =
        new Dictionary<UserRole, IReadOnlyCollection<string>>
        {
            [UserRole.Administrator] =
            [
                AppPermissions.UsersManage,
                AppPermissions.ReportsFinancial,
                AppPermissions.BackupRestore,
                AppPermissions.MembersManage,
                AppPermissions.SubscriptionManage,
                AppPermissions.AttendanceManage,
                AppPermissions.ProductManage,
                AppPermissions.SalesProcess,
                AppPermissions.ExpenseManage,
                AppPermissions.DashboardView
            ],
            [UserRole.Employee] =
            [
                AppPermissions.MembersManage,
                AppPermissions.SubscriptionManage,
                AppPermissions.AttendanceManage,
                AppPermissions.ProductManage,
                AppPermissions.SalesProcess,
                AppPermissions.ExpenseManage,
                AppPermissions.DashboardView
            ]
        };

    public bool HasPermission(UserRole role, string permission)
    {
        return PermissionsByRole.TryGetValue(role, out var permissions) && permissions.Contains(permission);
    }

    public IReadOnlyCollection<string> GetPermissions(UserRole role)
    {
        return PermissionsByRole.TryGetValue(role, out var permissions) ? permissions : [];
    }
}
