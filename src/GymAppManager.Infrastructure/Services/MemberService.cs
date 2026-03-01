using Dapper;
using FluentValidation;
using GymAppManager.Application.Common;
using GymAppManager.Application.Contracts;
using GymAppManager.Application.DTOs;
using GymAppManager.Application.Validation;
using GymAppManager.Domain.Enums;
using GymAppManager.Infrastructure.Data;
using System.Text;

namespace GymAppManager.Infrastructure.Services;

public sealed class MemberService : IMemberService
{
    private readonly ISqliteConnectionFactory _connectionFactory;
    private readonly ISettingsService _settingsService;
    private readonly IClock _clock;
    private readonly IValidator<SaveMemberRequest> _validator;

    public MemberService(
        ISqliteConnectionFactory connectionFactory,
        ISettingsService settingsService,
        IClock clock)
    {
        _connectionFactory = connectionFactory;
        _settingsService = settingsService;
        _clock = clock;
        _validator = new SaveMemberRequestValidator();
    }

    public async Task<IReadOnlyCollection<MemberDto>> ListAsync(MemberFilter filter, CancellationToken cancellationToken = default)
    {
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        var rows = (await connection.QueryAsync<MemberRow>(@"
SELECT m.id AS Id,
       m.member_number AS MemberNumber,
       m.first_name AS FirstName,
       m.last_name AS LastName,
       m.phone AS Phone,
       m.email AS Email,
       m.photo_path AS PhotoPath,
       m.emergency_contact AS EmergencyContact,
       m.notes AS Notes,
       m.is_archived AS IsArchived,
       m.created_at AS CreatedAt,
       m.updated_at AS UpdatedAt,
       CAST(ls.end_date AS TEXT) AS LastSubscriptionEndDate
FROM members m
LEFT JOIN (
    SELECT member_id, MAX(CAST(end_date AS TEXT)) AS end_date
    FROM subscriptions
    GROUP BY member_id
) ls ON ls.member_id = m.id
WHERE (@IncludeArchived = 1 OR m.is_archived = 0)
ORDER BY m.id DESC;",
            new { IncludeArchived = filter.IncludeArchived ? 1 : 0 })).ToList();

        var expireSoonDays = await _settingsService.GetExpireSoonDaysAsync(cancellationToken);
        var now = _clock.UtcNow;

        var projected = rows.Select(row => ToDto(row, expireSoonDays, now)).ToList();

        if (!string.IsNullOrWhiteSpace(filter.SearchTerm))
        {
            var term = filter.SearchTerm.Trim();
            projected = projected.Where(x =>
                    x.MemberNumber.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                    x.FirstName.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                    x.LastName.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                    x.Phone.Contains(term, StringComparison.OrdinalIgnoreCase))
                .ToList();
        }

        if (filter.SubscriptionStatus.HasValue)
        {
            projected = projected.Where(x => x.CurrentSubscriptionStatus == filter.SubscriptionStatus.Value).ToList();
        }

        return projected;
    }

    public async Task<MemberDto?> GetByIdAsync(long memberId, CancellationToken cancellationToken = default)
    {
        var all = await ListAsync(new MemberFilter(null, true, null), cancellationToken);
        return all.FirstOrDefault(x => x.Id == memberId);
    }

    public async Task<OperationResult<MemberDto>> SaveAsync(SaveMemberRequest request, long actorUserId, CancellationToken cancellationToken = default)
    {
        var validation = await _validator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            return OperationResult<MemberDto>.Failure(validation.Errors[0].ErrorMessage);
        }

        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        var now = _clock.UtcNow;
        if (request.Id is null)
        {
            var duplicate = await connection.ExecuteScalarAsync<long>(
                "SELECT COUNT(1) FROM members WHERE lower(member_number) = lower(@MemberNumber)",
                new { request.MemberNumber });

            if (duplicate > 0)
            {
                return OperationResult<MemberDto>.Failure("Member number already exists.");
            }

            var id = await connection.ExecuteScalarAsync<long>(@"
INSERT INTO members(member_number, first_name, last_name, phone, email, photo_path, emergency_contact, notes, is_archived, created_at, updated_at)
VALUES (@MemberNumber, @FirstName, @LastName, @Phone, @Email, @PhotoPath, @EmergencyContact, @Notes, 0, @Now, @Now)
RETURNING id;",
                new
                {
                    request.MemberNumber,
                    request.FirstName,
                    request.LastName,
                    request.Phone,
                    request.Email,
                    request.PhotoPath,
                    request.EmergencyContact,
                    request.Notes,
                    Now = SqlMapping.ToIso(now)
                });

            await InsertAuditAsync(connection, actorUserId, "members", "create", $"Member #{id} created");
            var dto = await GetByIdAsync(id, cancellationToken);
            return OperationResult<MemberDto>.Success(dto!);
        }

        var affected = await connection.ExecuteAsync(@"
UPDATE members
SET member_number = @MemberNumber,
    first_name = @FirstName,
    last_name = @LastName,
    phone = @Phone,
    email = @Email,
    photo_path = @PhotoPath,
    emergency_contact = @EmergencyContact,
    notes = @Notes,
    updated_at = @Now
WHERE id = @Id;",
            new
            {
                Id = request.Id.Value,
                request.MemberNumber,
                request.FirstName,
                request.LastName,
                request.Phone,
                request.Email,
                request.PhotoPath,
                request.EmergencyContact,
                request.Notes,
                Now = SqlMapping.ToIso(now)
            });

        if (affected == 0)
        {
            return OperationResult<MemberDto>.Failure("Member not found.");
        }

        await InsertAuditAsync(connection, actorUserId, "members", "update", $"Member #{request.Id.Value} updated");
        var updated = await GetByIdAsync(request.Id.Value, cancellationToken);
        return OperationResult<MemberDto>.Success(updated!);
    }

    public async Task<OperationResult> ArchiveAsync(long memberId, long actorUserId, CancellationToken cancellationToken = default)
    {
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        var affected = await connection.ExecuteAsync(@"
UPDATE members
SET is_archived = 1,
    updated_at = @Now
WHERE id = @Id;",
            new
            {
                Id = memberId,
                Now = SqlMapping.ToIso(_clock.UtcNow)
            });

        if (affected == 0)
        {
            return OperationResult.Failure("Member not found.");
        }

        await InsertAuditAsync(connection, actorUserId, "members", "archive", $"Member #{memberId} archived");
        return OperationResult.Success();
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

    private static MemberDto ToDto(MemberRow row, int expireSoonDays, DateTimeOffset now)
    {
        SubscriptionStatus? status = null;
        DateTimeOffset? endDate = null;
        var subscriptionEndRaw = ToNullableString(row.LastSubscriptionEndDate);
        if (!string.IsNullOrWhiteSpace(subscriptionEndRaw))
        {
            endDate = SqlMapping.ParseIso(subscriptionEndRaw!);
            status = SqlMapping.ComputeSubscriptionStatus(endDate.Value, expireSoonDays, now);
        }

        return new MemberDto(
            row.Id,
            row.MemberNumber,
            row.FirstName,
            row.LastName,
            row.Phone,
            row.Email,
            row.PhotoPath,
            row.EmergencyContact,
            row.Notes,
            row.IsArchived == 1,
            status,
            endDate,
            SqlMapping.ParseIso(row.CreatedAt),
            SqlMapping.ParseIso(row.UpdatedAt));
    }

    private sealed record MemberRow(
        long Id,
        string MemberNumber,
        string FirstName,
        string LastName,
        string Phone,
        string? Email,
        string? PhotoPath,
        string? EmergencyContact,
        string? Notes,
        long IsArchived,
        string CreatedAt,
        string UpdatedAt,
        byte[]? LastSubscriptionEndDate);

    private static string? ToNullableString(byte[]? value)
    {
        return value switch
        {
            null => null,
            byte[] bytes => Encoding.UTF8.GetString(bytes)
        };
    }
}
