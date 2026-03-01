using GymAppManager.Application.Contracts;
using GymAppManager.Desktop.Services;
using GymAppManager.Desktop.ViewModels;
using GymAppManager.Domain.Enums;
using GymAppManager.Infrastructure;
using GymAppManager.Infrastructure.Configuration;
using GymAppManager.Infrastructure.Data;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Serilog;
using System.IO;
using System.Windows;

namespace GymAppManager.Desktop;

public partial class App : System.Windows.Application
{
    private IServiceProvider? _serviceProvider;

    private async void OnStartup(object sender, StartupEventArgs e)
    {
        var config = new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.json", optional: true)
            .Build();

        var storageOptions = new AppStorageOptions();
        storageOptions.DataDirectory = config["Storage:DataDirectory"] ?? storageOptions.DataDirectory;
        storageOptions.DatabaseFileName = config["Storage:DatabaseFileName"] ?? storageOptions.DatabaseFileName;
        if (int.TryParse(config["Storage:SessionTimeoutMinutes"], out var timeout) && timeout > 0)
        {
            storageOptions.SessionTimeoutMinutes = timeout;
        }

        var dbPath = storageOptions.GetDatabasePath();
        var dataDir = Path.GetDirectoryName(dbPath) ?? AppContext.BaseDirectory;
        Directory.CreateDirectory(dataDir);

        Log.Logger = new LoggerConfiguration()
            .MinimumLevel.Information()
            .WriteTo.File(Path.Combine(dataDir, "gymappmanager-.log"), rollingInterval: RollingInterval.Day)
            .CreateLogger();

        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(config);

        services.AddLogging(builder =>
        {
            builder.ClearProviders();
            builder.AddSerilog(Log.Logger, dispose: true);
        });

        services.AddGymAppInfrastructure(options =>
        {
            options.DataDirectory = storageOptions.DataDirectory;
            options.DatabaseFileName = storageOptions.DatabaseFileName;
            options.SessionTimeoutMinutes = storageOptions.SessionTimeoutMinutes;
        });

        services.AddSingleton<IDialogService, DialogService>();
        services.AddSingleton<INotificationService, NotificationService>();
        services.AddSingleton<INavigationService, NavigationService>();

        services.AddSingleton<MainViewModel>();
        services.AddSingleton<MainWindow>();

        _serviceProvider = services.BuildServiceProvider();

        var initializer = _serviceProvider.GetRequiredService<DatabaseInitializer>();
        await initializer.InitializeAsync();

        var settingsService = _serviceProvider.GetRequiredService<ISettingsService>();
        var localizationService = _serviceProvider.GetRequiredService<ILocalizationService>();
        var languageSetting = await settingsService.GetAsync("language");
        localizationService.SetLanguage(
            string.Equals(languageSetting, "ar", StringComparison.OrdinalIgnoreCase)
                ? LanguageCode.Arabic
                : LanguageCode.French);

        var window = _serviceProvider.GetRequiredService<MainWindow>();
        window.Show();
    }
}
