namespace GymAppManager.Application.DTOs;

public sealed record AccessDecision(bool Granted, string Message, long? MemberId, string? MemberFullName, DateTimeOffset ProcessedAtUtc);
