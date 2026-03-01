namespace GymAppManager.Application.Contracts;

public interface IDialogService
{
    void ShowInfo(string message);
    void ShowError(string message);
}
