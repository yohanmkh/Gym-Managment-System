using FluentAssertions;
using GymAppManager.Domain.Enums;
using GymAppManager.Domain.Security;
using GymAppManager.Infrastructure.Services;

namespace GymAppManager.Tests.Unit.Services;

public sealed class RoleGuardServiceTests
{
    [Fact]
    public void Administrator_Should_Have_AdminPermissions()
    {
        var service = new RoleGuardService();

        service.HasPermission(UserRole.Administrator, AppPermissions.UsersManage).Should().BeTrue();
        service.HasPermission(UserRole.Administrator, AppPermissions.BackupRestore).Should().BeTrue();
    }

    [Fact]
    public void Employee_Should_Not_Have_AdminPermissions()
    {
        var service = new RoleGuardService();

        service.HasPermission(UserRole.Employee, AppPermissions.UsersManage).Should().BeFalse();
        service.HasPermission(UserRole.Employee, AppPermissions.ReportsFinancial).Should().BeFalse();
        service.HasPermission(UserRole.Employee, AppPermissions.SalesProcess).Should().BeTrue();
    }
}
