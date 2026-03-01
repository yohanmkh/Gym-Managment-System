using GymAppManager.Application.Common;
using GymAppManager.Application.DTOs;

namespace GymAppManager.Application.Contracts;

public interface IAttendanceService
{
    Task<OperationResult<AttendanceDto>> ManualCheckInAsync(ManualCheckInRequest request, CancellationToken cancellationToken = default);
    Task<IReadOnlyCollection<AttendanceDto>> ListAsync(DateTimeOffset? fromUtc, DateTimeOffset? toUtc, CancellationToken cancellationToken = default);
}
