using GymAppManager.Domain.Enums;

namespace GymAppManager.Infrastructure.Services;

internal static class SqlMapping
{
    public static string ToRoleName(UserRole role) => role switch
    {
        UserRole.Administrator => "Administrator",
        _ => "Employee"
    };

    public static UserRole ParseRole(string roleName) =>
        string.Equals(roleName, "Administrator", StringComparison.OrdinalIgnoreCase)
            ? UserRole.Administrator
            : UserRole.Employee;

    public static int ToDbStatus(AccountStatus status) => status == AccountStatus.Active ? 1 : 0;
    public static AccountStatus ParseAccountStatus(long status) => status == 1 ? AccountStatus.Active : AccountStatus.Inactive;

    public static string ToLanguageValue(LanguageCode code) => code == LanguageCode.Arabic ? "ar" : "fr";

    public static LanguageCode ParseLanguage(string? value) =>
        string.Equals(value, "ar", StringComparison.OrdinalIgnoreCase)
            ? LanguageCode.Arabic
            : LanguageCode.French;

    public static SubscriptionStatus ComputeSubscriptionStatus(DateTimeOffset endDate, int expireSoonDays, DateTimeOffset now)
    {
        var today = now.Date;
        if (endDate.Date < today)
        {
            return SubscriptionStatus.Expired;
        }

        var diffDays = (endDate.Date - today).Days;
        return diffDays <= expireSoonDays ? SubscriptionStatus.ExpiringSoon : SubscriptionStatus.Active;
    }

    public static string ToIso(DateTimeOffset value) => value.UtcDateTime.ToString("O");
    public static DateTimeOffset ParseIso(string value) => DateTimeOffset.Parse(value);
}
