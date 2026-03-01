namespace GymAppManager.Application.Contracts;

public interface IBackupService
{
    Task<string> BackupAsync(string destinationDirectory, CancellationToken cancellationToken = default);
}
