using Dapper;
using FluentValidation;
using GymAppManager.Application.Common;
using GymAppManager.Application.Contracts;
using GymAppManager.Application.DTOs;
using GymAppManager.Application.Validation;
using GymAppManager.Domain.Enums;
using GymAppManager.Infrastructure.Data;

namespace GymAppManager.Infrastructure.Services;

public sealed class UserService : IUserService
{
    private readonly ISqliteConnectionFactory _connectionFactory;
    private readonly IClock _clock;
    private readonly IValidator<CreateUserRequest> _createValidator;

    public UserService(ISqliteConnectionFactory connectionFactory, IClock clock)
    {
        _connectionFactory = connectionFactory;
        _clock = clock;
        _createValidator = new CreateUserRequestValidator();
    }

    public async Task<IReadOnlyCollection<UserDto>> ListAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        var rows = await connection.QueryAsync<UserRow>(@"
SELECT u.id AS Id,
       u.username AS Username,
       u.display_name AS DisplayName,
       u.status AS Status,
       u.created_at AS CreatedAt,
       u.updated_at AS UpdatedAt,
       r.name AS RoleName
FROM users u
JOIN user_role_map urm ON urm.user_id = u.id
JOIN roles r ON r.id = urm.role_id
WHERE u.is_archived = 0
ORDER BY u.id DESC;");

        return rows.Select(ToDto).ToList();
    }

    public async Task<OperationResult<UserDto>> CreateAsync(CreateUserRequest request, long actorUserId, CancellationToken cancellationToken = default)
    {
        var validation = await _createValidator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            return OperationResult<UserDto>.Failure(validation.Errors[0].ErrorMessage);
        }

        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        var exists = await connection.ExecuteScalarAsync<long>(
            "SELECT COUNT(1) FROM users WHERE lower(username) = lower(@Username)",
            new { request.Username });

        if (exists > 0)
        {
            return OperationResult<UserDto>.Failure("Username already exists.");
        }

        var now = _clock.UtcNow;
        var roleId = await connection.ExecuteScalarAsync<long>(
            "SELECT id FROM roles WHERE name = @Name",
            new { Name = SqlMapping.ToRoleName(request.Role) });

        await using var tx = await connection.BeginTransactionAsync(cancellationToken);
        try
        {
            var userId = await connection.ExecuteScalarAsync<long>(@"
INSERT INTO users(username, display_name, password_hash, status, is_archived, created_at, updated_at)
VALUES (@Username, @DisplayName, @PasswordHash, 1, 0, @Now, @Now)
RETURNING id;",
                new
                {
                    request.Username,
                    request.DisplayName,
                    PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.Password),
                    Now = SqlMapping.ToIso(now)
                }, tx);

            await connection.ExecuteAsync(
                "INSERT INTO user_role_map(user_id, role_id) VALUES(@UserId, @RoleId)",
                new { UserId = userId, RoleId = roleId }, tx);

            await InsertUserAuditAsync(connection, tx, userId, actorUserId, "create", "User created");
            await tx.CommitAsync(cancellationToken);

            return OperationResult<UserDto>.Success(new UserDto(
                userId,
                request.Username,
                request.DisplayName,
                request.Role,
                AccountStatus.Active,
                now,
                now));
        }
        catch
        {
            await tx.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public async Task<OperationResult> UpdateAsync(UpdateUserRequest request, long actorUserId, CancellationToken cancellationToken = default)
    {
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        var roleId = await connection.ExecuteScalarAsync<long>(
            "SELECT id FROM roles WHERE name = @Name",
            new { Name = SqlMapping.ToRoleName(request.Role) });

        await using var tx = await connection.BeginTransactionAsync(cancellationToken);
        try
        {
            var affected = await connection.ExecuteAsync(@"
UPDATE users
SET display_name = @DisplayName,
    updated_at = @Now
WHERE id = @UserId AND is_archived = 0;",
                new
                {
                    request.DisplayName,
                    request.UserId,
                    Now = SqlMapping.ToIso(_clock.UtcNow)
                }, tx);

            if (affected == 0)
            {
                await tx.RollbackAsync(cancellationToken);
                return OperationResult.Failure("User not found.");
            }

            await connection.ExecuteAsync(
                "UPDATE user_role_map SET role_id = @RoleId WHERE user_id = @UserId",
                new { RoleId = roleId, request.UserId }, tx);

            await InsertUserAuditAsync(connection, tx, request.UserId, actorUserId, "update", "User updated");
            await tx.CommitAsync(cancellationToken);
            return OperationResult.Success();
        }
        catch
        {
            await tx.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public async Task<OperationResult> ChangePasswordAsync(ChangePasswordRequest request, long actorUserId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.NewPassword) || request.NewPassword.Length < 10)
        {
            return OperationResult.Failure("Password must be at least 10 characters.");
        }

        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        await using var tx = await connection.BeginTransactionAsync(cancellationToken);
        try
        {
            var affected = await connection.ExecuteAsync(@"
UPDATE users
SET password_hash = @PasswordHash,
    updated_at = @Now
WHERE id = @UserId AND is_archived = 0;",
                new
                {
                    request.UserId,
                    PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.NewPassword),
                    Now = SqlMapping.ToIso(_clock.UtcNow)
                }, tx);

            if (affected == 0)
            {
                await tx.RollbackAsync(cancellationToken);
                return OperationResult.Failure("User not found.");
            }

            await InsertUserAuditAsync(connection, tx, request.UserId, actorUserId, "change_password", "Password changed");
            await tx.CommitAsync(cancellationToken);
            return OperationResult.Success();
        }
        catch
        {
            await tx.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public async Task<OperationResult> SetStatusAsync(long userId, AccountStatus status, long actorUserId, CancellationToken cancellationToken = default)
    {
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        var affected = await connection.ExecuteAsync(@"
UPDATE users
SET status = @Status,
    updated_at = @Now
WHERE id = @UserId AND is_archived = 0;",
            new
            {
                Status = SqlMapping.ToDbStatus(status),
                UserId = userId,
                Now = SqlMapping.ToIso(_clock.UtcNow)
            });

        if (affected == 0)
        {
            return OperationResult.Failure("User not found.");
        }

        await connection.ExecuteAsync(@"
INSERT INTO user_audit_log(user_id, actor_user_id, action, details, created_at)
VALUES(@UserId, @ActorUserId, @Action, @Details, @CreatedAt)",
            new
            {
                UserId = userId,
                ActorUserId = actorUserId,
                Action = "status_change",
                Details = $"Status => {status}",
                CreatedAt = SqlMapping.ToIso(_clock.UtcNow)
            });

        return OperationResult.Success();
    }

    private async Task InsertUserAuditAsync(
        Microsoft.Data.Sqlite.SqliteConnection connection,
        System.Data.Common.DbTransaction tx,
        long userId,
        long actorUserId,
        string action,
        string details)
    {
        await connection.ExecuteAsync(@"
INSERT INTO user_audit_log(user_id, actor_user_id, action, details, created_at)
VALUES(@UserId, @ActorUserId, @Action, @Details, @CreatedAt)",
            new
            {
                UserId = userId,
                ActorUserId = actorUserId,
                Action = action,
                Details = details,
                CreatedAt = SqlMapping.ToIso(_clock.UtcNow)
            }, tx);
    }

    private static UserDto ToDto(UserRow row)
    {
        return new UserDto(
            row.Id,
            row.Username,
            row.DisplayName,
            SqlMapping.ParseRole(row.RoleName),
            SqlMapping.ParseAccountStatus(row.Status),
            SqlMapping.ParseIso(row.CreatedAt),
            SqlMapping.ParseIso(row.UpdatedAt));
    }

    private sealed record UserRow(long Id, string Username, string DisplayName, long Status, string CreatedAt, string UpdatedAt, string RoleName);
}
