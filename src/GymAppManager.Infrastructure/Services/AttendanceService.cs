using Dapper;
using GymAppManager.Application.Common;
using GymAppManager.Application.Contracts;
using GymAppManager.Application.DTOs;
using GymAppManager.Infrastructure.Data;

namespace GymAppManager.Infrastructure.Services;

public sealed class AttendanceService : IAttendanceService
{
    private readonly ISqliteConnectionFactory _connectionFactory;
    private readonly IClock _clock;

    public AttendanceService(ISqliteConnectionFactory connectionFactory, IClock clock)
    {
        _connectionFactory = connectionFactory;
        _clock = clock;
    }

    public async Task<OperationResult<AttendanceDto>> ManualCheckInAsync(ManualCheckInRequest request, CancellationToken cancellationToken = default)
    {
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);

        var member = await connection.QuerySingleOrDefaultAsync<MemberRow>(
            "SELECT id AS Id, first_name AS FirstName, last_name AS LastName FROM members WHERE id = @Id AND is_archived = 0",
            new { Id = request.MemberId });

        if (member is null)
        {
            return OperationResult<AttendanceDto>.Failure("Member not found.");
        }

        var now = _clock.UtcNow;
        var id = await connection.ExecuteScalarAsync<long>(@"
INSERT INTO attendance(member_id, employee_id, checked_in_at, direction, source, gate_id)
VALUES(@MemberId, @EmployeeId, @CheckedInAt, @Direction, 'manual', 1)
RETURNING id;",
            new
            {
                MemberId = request.MemberId,
                EmployeeId = request.EmployeeId,
                CheckedInAt = SqlMapping.ToIso(now),
                request.Direction
            });

        var dto = new AttendanceDto(
            id,
            request.MemberId,
            $"{member.FirstName} {member.LastName}",
            request.EmployeeId,
            now,
            request.Direction,
            "manual");

        return OperationResult<AttendanceDto>.Success(dto);
    }

    public async Task<IReadOnlyCollection<AttendanceDto>> ListAsync(DateTimeOffset? fromUtc, DateTimeOffset? toUtc, CancellationToken cancellationToken = default)
    {
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        var rows = await connection.QueryAsync<AttendanceRow>(@"
SELECT a.id AS Id,
       a.member_id AS MemberId,
       m.first_name AS FirstName,
       m.last_name AS LastName,
       a.employee_id AS EmployeeId,
       a.checked_in_at AS CheckedInAt,
       a.direction AS Direction,
       a.source AS Source
FROM attendance a
JOIN members m ON m.id = a.member_id
WHERE (@FromUtc IS NULL OR a.checked_in_at >= @FromUtc)
  AND (@ToUtc IS NULL OR a.checked_in_at <= @ToUtc)
ORDER BY a.checked_in_at DESC;",
            new
            {
                FromUtc = fromUtc.HasValue ? SqlMapping.ToIso(fromUtc.Value) : null,
                ToUtc = toUtc.HasValue ? SqlMapping.ToIso(toUtc.Value) : null
            });

        return rows.Select(row => new AttendanceDto(
            row.Id,
            row.MemberId,
            $"{row.FirstName} {row.LastName}",
            row.EmployeeId,
            SqlMapping.ParseIso(row.CheckedInAt),
            row.Direction,
            row.Source)).ToList();
    }

    private sealed record MemberRow(long Id, string FirstName, string LastName);

    private sealed record AttendanceRow(
        long Id,
        long MemberId,
        string FirstName,
        string LastName,
        long EmployeeId,
        string CheckedInAt,
        string Direction,
        string Source);
}
