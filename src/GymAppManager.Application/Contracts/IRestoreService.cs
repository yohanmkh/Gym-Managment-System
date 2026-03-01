using GymAppManager.Application.Common;

namespace GymAppManager.Application.Contracts;

public interface IRestoreService
{
    Task<OperationResult> RestoreAsync(string backupFilePath, CancellationToken cancellationToken = default);
}
