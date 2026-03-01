namespace GymAppManager.Application.Contracts;

public interface INotificationService
{
    void NotifySuccess(string message);
    void NotifyWarning(string message);
    void NotifyError(string message);
}
