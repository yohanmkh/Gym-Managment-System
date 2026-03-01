using GymAppManager.Application.Contracts;
using GymAppManager.Infrastructure.Configuration;
using GymAppManager.Infrastructure.Data;
using GymAppManager.Infrastructure.Localization;
using GymAppManager.Infrastructure.Reporting;
using GymAppManager.Infrastructure.Services;
using GymAppManager.Hardware.Abstractions.Contracts;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Serilog;

namespace GymAppManager.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddGymAppInfrastructure(
        this IServiceCollection services,
        Action<AppStorageOptions>? configureOptions = null)
    {
        services.AddOptions<AppStorageOptions>();
        if (configureOptions is not null)
        {
            services.Configure(configureOptions);
        }

        services.AddSingleton<IClock, SystemClock>();
        services.AddSingleton<ISqliteConnectionFactory, SqliteConnectionFactory>();
        services.AddSingleton<DatabaseInitializer>();

        services.AddSingleton<IRoleGuardService, RoleGuardService>();
        services.AddSingleton<ILocalizationService, LocalizationService>();

        services.AddSingleton<IAuthService, AuthService>();
        services.AddSingleton<IUserService, UserService>();
        services.AddSingleton<IMemberService, MemberService>();
        services.AddSingleton<ISubscriptionService, SubscriptionService>();
        services.AddSingleton<IAttendanceService, AttendanceService>();
        services.AddSingleton<IProductService, ProductService>();
        services.AddSingleton<IStockService, StockService>();
        services.AddSingleton<ISalesService, SalesService>();
        services.AddSingleton<IPaymentService, PaymentService>();
        services.AddSingleton<IExpenseService, ExpenseService>();
        services.AddSingleton<IFinanceJournalService, FinanceJournalService>();
        services.AddSingleton<IDashboardService, DashboardService>();
        services.AddSingleton<IReportService, ReportService>();
        services.AddSingleton<IBackupService, BackupService>();
        services.AddSingleton<IRestoreService, RestoreService>();
        services.AddSingleton<ISettingsService, SettingsService>();
        services.AddSingleton<IAccessControlService, AccessControlService>();

        services.AddSingleton<IRfidReader, SimulatedRfidReader>();
        services.AddSingleton<ITurnstileController, NoOpTurnstileController>();

        return services;
    }

    public static ILoggingBuilder AddGymAppFileLogging(this ILoggingBuilder loggingBuilder, IServiceProvider serviceProvider)
    {
        var storage = serviceProvider.GetRequiredService<IOptions<AppStorageOptions>>().Value;
        var dataPath = storage.GetDatabasePath();
        var dataDir = Path.GetDirectoryName(dataPath) ?? AppContext.BaseDirectory;
        Directory.CreateDirectory(dataDir);
        var logFile = Path.Combine(dataDir, "gymappmanager-.log");

        Log.Logger = new LoggerConfiguration()
            .MinimumLevel.Information()
            .WriteTo.File(logFile, rollingInterval: RollingInterval.Day)
            .CreateLogger();

        loggingBuilder.AddSerilog(Log.Logger, dispose: true);
        return loggingBuilder;
    }
}
