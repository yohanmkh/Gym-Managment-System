namespace GymAppManager.Application.DTOs;

public sealed record ManualCheckInRequest(long MemberId, long EmployeeId, string Direction = "entry");

public sealed record AttendanceDto(
    long Id,
    long MemberId,
    string MemberFullName,
    long EmployeeId,
    DateTimeOffset CheckedInAt,
    string Direction,
    string Source);
