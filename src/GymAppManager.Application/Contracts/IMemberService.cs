using GymAppManager.Application.Common;
using GymAppManager.Application.DTOs;

namespace GymAppManager.Application.Contracts;

public interface IMemberService
{
    Task<IReadOnlyCollection<MemberDto>> ListAsync(MemberFilter filter, CancellationToken cancellationToken = default);
    Task<MemberDto?> GetByIdAsync(long memberId, CancellationToken cancellationToken = default);
    Task<OperationResult<MemberDto>> SaveAsync(SaveMemberRequest request, long actorUserId, CancellationToken cancellationToken = default);
    Task<OperationResult> ArchiveAsync(long memberId, long actorUserId, CancellationToken cancellationToken = default);
}
