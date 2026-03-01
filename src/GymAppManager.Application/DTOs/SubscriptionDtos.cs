using GymAppManager.Domain.Enums;

namespace GymAppManager.Application.DTOs;

public sealed record SubscriptionTypeDto(
    long Id,
    string Name,
    int DurationDays,
    decimal StandardPrice,
    bool IsActive,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

public sealed record SaveSubscriptionTypeRequest(long? Id, string Name, int DurationDays, decimal StandardPrice, bool IsActive);

public sealed record CreateSubscriptionRequest(
    long MemberId,
    long SubscriptionTypeId,
    DateTimeOffset StartDate,
    decimal? OverrideCollectedPrice,
    long EmployeeId);

public sealed record RenewSubscriptionRequest(
    long MemberId,
    long SubscriptionTypeId,
    decimal? OverrideCollectedPrice,
    long EmployeeId);

public sealed record SubscriptionDto(
    long Id,
    long MemberId,
    long SubscriptionTypeId,
    string SubscriptionTypeName,
    DateTimeOffset StartDate,
    DateTimeOffset EndDate,
    decimal StandardPrice,
    decimal CollectedPrice,
    long EmployeeId,
    SubscriptionStatus Status,
    DateTimeOffset CreatedAt);
