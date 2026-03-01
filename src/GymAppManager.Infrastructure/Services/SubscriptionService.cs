using Dapper;
using FluentValidation;
using GymAppManager.Application.Common;
using GymAppManager.Application.Contracts;
using GymAppManager.Application.DTOs;
using GymAppManager.Application.Validation;
using GymAppManager.Domain.Enums;
using GymAppManager.Infrastructure.Data;

namespace GymAppManager.Infrastructure.Services;

public sealed class SubscriptionService : ISubscriptionService
{
    private readonly ISqliteConnectionFactory _connectionFactory;
    private readonly ISettingsService _settingsService;
    private readonly IClock _clock;
    private readonly IValidator<CreateSubscriptionRequest> _createValidator;

    public SubscriptionService(
        ISqliteConnectionFactory connectionFactory,
        ISettingsService settingsService,
        IClock clock)
    {
        _connectionFactory = connectionFactory;
        _settingsService = settingsService;
        _clock = clock;
        _createValidator = new CreateSubscriptionRequestValidator();
    }

    public async Task<IReadOnlyCollection<SubscriptionTypeDto>> ListTypesAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        var rows = await connection.QueryAsync<SubscriptionTypeRow>(@"
SELECT id AS Id,
       name AS Name,
       duration_days AS DurationDays,
       standard_price AS StandardPrice,
       is_active AS IsActive,
       created_at AS CreatedAt,
       updated_at AS UpdatedAt
FROM subscription_types
ORDER BY id DESC;");

        return rows.Select(r => new SubscriptionTypeDto(
            r.Id,
            r.Name,
            (int)r.DurationDays,
            (decimal)r.StandardPrice,
            r.IsActive == 1,
            SqlMapping.ParseIso(r.CreatedAt),
            SqlMapping.ParseIso(r.UpdatedAt))).ToList();
    }

    public async Task<OperationResult<SubscriptionTypeDto>> SaveTypeAsync(SaveSubscriptionTypeRequest request, long actorUserId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.Name) || request.DurationDays <= 0 || request.StandardPrice < 0)
        {
            return OperationResult<SubscriptionTypeDto>.Failure("Invalid subscription type data.");
        }

        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        var now = _clock.UtcNow;

        if (request.Id is null)
        {
            var id = await connection.ExecuteScalarAsync<long>(@"
INSERT INTO subscription_types(name, duration_days, standard_price, is_active, created_at, updated_at)
VALUES(@Name, @DurationDays, @StandardPrice, @IsActive, @Now, @Now)
RETURNING id;",
                new
                {
                    request.Name,
                    request.DurationDays,
                    request.StandardPrice,
                    IsActive = request.IsActive ? 1 : 0,
                    Now = SqlMapping.ToIso(now)
                });

            await InsertAuditAsync(connection, actorUserId, "subscriptions", "type_create", $"Type #{id} created");
            return OperationResult<SubscriptionTypeDto>.Success(new SubscriptionTypeDto(
                id,
                request.Name,
                request.DurationDays,
                request.StandardPrice,
                request.IsActive,
                now,
                now));
        }

        var affected = await connection.ExecuteAsync(@"
UPDATE subscription_types
SET name = @Name,
    duration_days = @DurationDays,
    standard_price = @StandardPrice,
    is_active = @IsActive,
    updated_at = @Now
WHERE id = @Id;",
            new
            {
                Id = request.Id.Value,
                request.Name,
                request.DurationDays,
                request.StandardPrice,
                IsActive = request.IsActive ? 1 : 0,
                Now = SqlMapping.ToIso(now)
            });

        if (affected == 0)
        {
            return OperationResult<SubscriptionTypeDto>.Failure("Subscription type not found.");
        }

        await InsertAuditAsync(connection, actorUserId, "subscriptions", "type_update", $"Type #{request.Id.Value} updated");
        return OperationResult<SubscriptionTypeDto>.Success(new SubscriptionTypeDto(
            request.Id.Value,
            request.Name,
            request.DurationDays,
            request.StandardPrice,
            request.IsActive,
            now,
            now));
    }

    public async Task<IReadOnlyCollection<SubscriptionDto>> ListByMemberAsync(long memberId, CancellationToken cancellationToken = default)
    {
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        var rows = await connection.QueryAsync<SubscriptionRow>(@"
SELECT s.id AS Id,
       s.member_id AS MemberId,
       s.subscription_type_id AS SubscriptionTypeId,
       st.name AS SubscriptionTypeName,
       s.start_date AS StartDate,
       s.end_date AS EndDate,
       s.standard_price AS StandardPrice,
       s.collected_price AS CollectedPrice,
       s.employee_id AS EmployeeId,
       s.created_at AS CreatedAt
FROM subscriptions s
JOIN subscription_types st ON st.id = s.subscription_type_id
WHERE s.member_id = @MemberId
ORDER BY s.start_date DESC;", new { MemberId = memberId });

        var expireSoonDays = await _settingsService.GetExpireSoonDaysAsync(cancellationToken);
        var now = _clock.UtcNow;

        return rows.Select(row =>
        {
            var end = SqlMapping.ParseIso(row.EndDate);
            return new SubscriptionDto(
                row.Id,
                row.MemberId,
                row.SubscriptionTypeId,
                row.SubscriptionTypeName,
                SqlMapping.ParseIso(row.StartDate),
                end,
                (decimal)row.StandardPrice,
                (decimal)row.CollectedPrice,
                row.EmployeeId,
                SqlMapping.ComputeSubscriptionStatus(end, expireSoonDays, now),
                SqlMapping.ParseIso(row.CreatedAt));
        }).ToList();
    }

    public async Task<OperationResult<SubscriptionDto>> CreateAsync(CreateSubscriptionRequest request, CancellationToken cancellationToken = default)
    {
        var validation = await _createValidator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            return OperationResult<SubscriptionDto>.Failure(validation.Errors[0].ErrorMessage);
        }

        return await CreateInternalAsync(request, cancellationToken);
    }

    public async Task<OperationResult<SubscriptionDto>> RenewAsync(RenewSubscriptionRequest request, CancellationToken cancellationToken = default)
    {
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        var lastEnd = await connection.ExecuteScalarAsync<string?>(
            "SELECT MAX(end_date) FROM subscriptions WHERE member_id = @MemberId",
            new { request.MemberId });

        var now = _clock.UtcNow;
        var start = now;
        if (!string.IsNullOrWhiteSpace(lastEnd))
        {
            var parsedLastEnd = SqlMapping.ParseIso(lastEnd!);
            var candidate = parsedLastEnd.AddDays(1);
            if (candidate > start)
            {
                start = candidate;
            }
        }

        return await CreateInternalAsync(
            new CreateSubscriptionRequest(
                request.MemberId,
                request.SubscriptionTypeId,
                start,
                request.OverrideCollectedPrice,
                request.EmployeeId),
            cancellationToken);
    }

    private async Task<OperationResult<SubscriptionDto>> CreateInternalAsync(CreateSubscriptionRequest request, CancellationToken cancellationToken)
    {
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);

        var memberExists = await connection.ExecuteScalarAsync<long>(
            "SELECT COUNT(1) FROM members WHERE id = @MemberId AND is_archived = 0",
            new { request.MemberId });
        if (memberExists == 0)
        {
            return OperationResult<SubscriptionDto>.Failure("Member not found.");
        }

        var subType = await connection.QuerySingleOrDefaultAsync<SubscriptionTypeInfo>(@"
SELECT id AS Id,
       name AS Name,
       duration_days AS DurationDays,
       standard_price AS StandardPrice,
       is_active AS IsActive
FROM subscription_types
WHERE id = @Id;", new { Id = request.SubscriptionTypeId });

        if (subType is null || subType.IsActive == 0)
        {
            return OperationResult<SubscriptionDto>.Failure("Subscription type not found or inactive.");
        }

        var startDate = request.StartDate;
        var endDate = startDate.AddDays(subType.DurationDays);

        var overlapCount = await connection.ExecuteScalarAsync<long>(@"
SELECT COUNT(1)
FROM subscriptions
WHERE member_id = @MemberId
  AND NOT (end_date < @StartDate OR start_date > @EndDate);",
            new
            {
                MemberId = request.MemberId,
                StartDate = SqlMapping.ToIso(startDate),
                EndDate = SqlMapping.ToIso(endDate)
            });

        if (overlapCount > 0)
        {
            return OperationResult<SubscriptionDto>.Failure("Subscription period overlaps with existing subscription.");
        }

        var collectedPrice = request.OverrideCollectedPrice ?? (decimal)subType.StandardPrice;
        if (collectedPrice < 0)
        {
            return OperationResult<SubscriptionDto>.Failure("Collected amount cannot be negative.");
        }

        var now = _clock.UtcNow;

        await using var tx = await connection.BeginTransactionAsync(cancellationToken);
        try
        {
            var subscriptionId = await connection.ExecuteScalarAsync<long>(@"
INSERT INTO subscriptions(member_id, subscription_type_id, start_date, end_date, standard_price, collected_price, employee_id, created_at)
VALUES(@MemberId, @SubscriptionTypeId, @StartDate, @EndDate, @StandardPrice, @CollectedPrice, @EmployeeId, @CreatedAt)
RETURNING id;",
                new
                {
                    MemberId = request.MemberId,
                    SubscriptionTypeId = request.SubscriptionTypeId,
                    StartDate = SqlMapping.ToIso(startDate),
                    EndDate = SqlMapping.ToIso(endDate),
                    StandardPrice = (decimal)subType.StandardPrice,
                    CollectedPrice = collectedPrice,
                    EmployeeId = request.EmployeeId,
                    CreatedAt = SqlMapping.ToIso(now)
                }, tx);

            var paymentId = await connection.ExecuteScalarAsync<long>(@"
INSERT INTO payments(type, amount, employee_id, member_id, sale_id, reference, created_at)
VALUES(@Type, @Amount, @EmployeeId, @MemberId, NULL, @Reference, @CreatedAt)
RETURNING id;",
                new
                {
                    Type = (int)PaymentType.Subscription,
                    Amount = collectedPrice,
                    EmployeeId = request.EmployeeId,
                    MemberId = request.MemberId,
                    Reference = $"Subscription:{subscriptionId}",
                    CreatedAt = SqlMapping.ToIso(now)
                }, tx);

            await connection.ExecuteAsync(@"
INSERT INTO cash_journal(entry_type, amount, reference_type, reference_id, employee_id, created_at)
VALUES(@EntryType, @Amount, @ReferenceType, @ReferenceId, @EmployeeId, @CreatedAt)",
                new
                {
                    EntryType = "IN",
                    Amount = collectedPrice,
                    ReferenceType = "subscription_payment",
                    ReferenceId = paymentId,
                    EmployeeId = request.EmployeeId,
                    CreatedAt = SqlMapping.ToIso(now)
                }, tx);

            await connection.ExecuteAsync(@"
INSERT INTO app_audit_log(actor_user_id, area, action, details, created_at)
VALUES(@ActorUserId, @Area, @Action, @Details, @CreatedAt)",
                new
                {
                    ActorUserId = request.EmployeeId,
                    Area = "subscriptions",
                    Action = "create",
                    Details = $"Subscription #{subscriptionId}",
                    CreatedAt = SqlMapping.ToIso(now)
                }, tx);

            await tx.CommitAsync(cancellationToken);

            var expireSoonDays = await _settingsService.GetExpireSoonDaysAsync(cancellationToken);
            var status = SqlMapping.ComputeSubscriptionStatus(endDate, expireSoonDays, now);
            return OperationResult<SubscriptionDto>.Success(new SubscriptionDto(
                subscriptionId,
                request.MemberId,
                request.SubscriptionTypeId,
                subType.Name,
                startDate,
                endDate,
                (decimal)subType.StandardPrice,
                collectedPrice,
                request.EmployeeId,
                status,
                now));
        }
        catch
        {
            await tx.RollbackAsync(cancellationToken);
            throw;
        }
    }

    private async Task InsertAuditAsync(
        Microsoft.Data.Sqlite.SqliteConnection connection,
        long actorUserId,
        string area,
        string action,
        string details)
    {
        await connection.ExecuteAsync(@"
INSERT INTO app_audit_log(actor_user_id, area, action, details, created_at)
VALUES(@ActorUserId, @Area, @Action, @Details, @CreatedAt)",
            new
            {
                ActorUserId = actorUserId,
                Area = area,
                Action = action,
                Details = details,
                CreatedAt = SqlMapping.ToIso(_clock.UtcNow)
            });
    }

    private sealed record SubscriptionTypeRow(
        long Id,
        string Name,
        long DurationDays,
        double StandardPrice,
        long IsActive,
        string CreatedAt,
        string UpdatedAt);

    private sealed record SubscriptionTypeInfo(long Id, string Name, long DurationDays, double StandardPrice, long IsActive);

    private sealed record SubscriptionRow(
        long Id,
        long MemberId,
        long SubscriptionTypeId,
        string SubscriptionTypeName,
        string StartDate,
        string EndDate,
        double StandardPrice,
        double CollectedPrice,
        long EmployeeId,
        string CreatedAt);
}
