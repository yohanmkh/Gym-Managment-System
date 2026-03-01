using GymAppManager.Application.Contracts;

namespace GymAppManager.Desktop.Services;

public sealed class NavigationService : INavigationService
{
    public string CurrentDestination { get; private set; } = "dashboard";

    public void Navigate(string destination)
    {
        CurrentDestination = destination;
    }
}
