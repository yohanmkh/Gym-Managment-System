using GymAppManager.Domain.Enums;

namespace GymAppManager.Application.DTOs;

public sealed record MemberDto(
    long Id,
    string MemberNumber,
    string FirstName,
    string LastName,
    string Phone,
    string? Email,
    string? PhotoPath,
    string? EmergencyContact,
    string? Notes,
    bool IsArchived,
    SubscriptionStatus? CurrentSubscriptionStatus,
    DateTimeOffset? CurrentSubscriptionEndDate,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

public sealed record SaveMemberRequest(
    long? Id,
    string MemberNumber,
    string FirstName,
    string LastName,
    string Phone,
    string? Email,
    string? PhotoPath,
    string? EmergencyContact,
    string? Notes);

public sealed record MemberFilter(
    string? SearchTerm,
    bool IncludeArchived,
    SubscriptionStatus? SubscriptionStatus);
