using Dapper;
using FluentValidation;
using GymAppManager.Application.Common;
using GymAppManager.Application.Contracts;
using GymAppManager.Application.DTOs;
using GymAppManager.Application.Validation;
using GymAppManager.Domain.Enums;
using GymAppManager.Infrastructure.Data;

namespace GymAppManager.Infrastructure.Services;

public sealed class AuthService : IAuthService
{
    private readonly ISqliteConnectionFactory _connectionFactory;
    private readonly IClock _clock;
    private readonly IValidator<LoginRequest> _validator;

    public AuthService(ISqliteConnectionFactory connectionFactory, IClock clock)
    {
        _connectionFactory = connectionFactory;
        _clock = clock;
        _validator = new LoginRequestValidator();
    }

    public async Task<OperationResult<AuthResponse>> LoginAsync(LoginRequest request, CancellationToken cancellationToken = default)
    {
        var validation = await _validator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            return OperationResult<AuthResponse>.Failure(validation.Errors[0].ErrorMessage);
        }

        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        var user = await connection.QuerySingleOrDefaultAsync<LoginUserRow>(@"
SELECT u.id AS Id,
       u.username AS Username,
       u.display_name AS DisplayName,
       u.password_hash AS PasswordHash,
       u.status AS Status,
       r.name AS RoleName
FROM users u
JOIN user_role_map urm ON urm.user_id = u.id
JOIN roles r ON r.id = urm.role_id
WHERE lower(u.username) = lower(@Username)
  AND u.is_archived = 0;", new { request.Username });

        if (user is null)
        {
            return OperationResult<AuthResponse>.Failure("Invalid credentials.");
        }

        if (SqlMapping.ParseAccountStatus(user.Status) != AccountStatus.Active)
        {
            return OperationResult<AuthResponse>.Failure("Account is inactive.");
        }

        if (!BCrypt.Net.BCrypt.Verify(request.Password, user.PasswordHash))
        {
            return OperationResult<AuthResponse>.Failure("Invalid credentials.");
        }

        var now = _clock.UtcNow;
        var timeoutMinutes = await GetSessionTimeoutMinutesAsync(connection);
        var expires = now.AddMinutes(timeoutMinutes);
        var token = Guid.NewGuid().ToString("N");

        await connection.ExecuteAsync(@"
INSERT INTO sessions(user_id, session_token, issued_at, expires_at, last_activity_at, is_active)
VALUES (@UserId, @Token, @IssuedAt, @ExpiresAt, @LastActivityAt, 1);",
            new
            {
                UserId = user.Id,
                Token = token,
                IssuedAt = SqlMapping.ToIso(now),
                ExpiresAt = SqlMapping.ToIso(expires),
                LastActivityAt = SqlMapping.ToIso(now)
            });

        return OperationResult<AuthResponse>.Success(new AuthResponse(
            token,
            user.Id,
            user.Username,
            user.DisplayName,
            SqlMapping.ParseRole(user.RoleName),
            expires));
    }

    public async Task LogoutAsync(string sessionToken, CancellationToken cancellationToken = default)
    {
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        await connection.ExecuteAsync(
            "UPDATE sessions SET is_active = 0 WHERE session_token = @Token",
            new { Token = sessionToken });
    }

    public async Task<UserSessionDto?> GetSessionAsync(string sessionToken, CancellationToken cancellationToken = default)
    {
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        var row = await connection.QuerySingleOrDefaultAsync<SessionRow>(@"
SELECT s.session_token AS SessionToken,
       s.user_id AS UserId,
       s.expires_at AS ExpiresAt,
       s.last_activity_at AS LastActivityAt,
       s.is_active AS IsActive,
       u.username AS Username,
       u.display_name AS DisplayName,
       u.status AS UserStatus,
       r.name AS RoleName
FROM sessions s
JOIN users u ON u.id = s.user_id
JOIN user_role_map urm ON urm.user_id = u.id
JOIN roles r ON r.id = urm.role_id
WHERE s.session_token = @Token;", new { Token = sessionToken });

        if (row is null || row.IsActive != 1 || row.UserStatus != 1)
        {
            return null;
        }

        var now = _clock.UtcNow;
        var expiresAt = SqlMapping.ParseIso(row.ExpiresAt);
        var lastActivityAt = SqlMapping.ParseIso(row.LastActivityAt);
        var timeoutMinutes = await GetSessionTimeoutMinutesAsync(connection);

        if (expiresAt <= now || now - lastActivityAt > TimeSpan.FromMinutes(timeoutMinutes))
        {
            await connection.ExecuteAsync(
                "UPDATE sessions SET is_active = 0 WHERE session_token = @Token",
                new { Token = sessionToken });
            return null;
        }

        await connection.ExecuteAsync(
            "UPDATE sessions SET last_activity_at = @LastActivity WHERE session_token = @Token",
            new
            {
                LastActivity = SqlMapping.ToIso(now),
                Token = sessionToken
            });

        return new UserSessionDto(
            row.SessionToken,
            row.UserId,
            row.Username,
            row.DisplayName,
            SqlMapping.ParseRole(row.RoleName),
            expiresAt,
            now);
    }

    private static async Task<int> GetSessionTimeoutMinutesAsync(Microsoft.Data.Sqlite.SqliteConnection connection)
    {
        var value = await connection.ExecuteScalarAsync<string?>(
            "SELECT value FROM settings WHERE key = 'session_timeout_minutes' LIMIT 1");

        return int.TryParse(value, out var parsed) && parsed > 0 ? parsed : 120;
    }

    private sealed record LoginUserRow(long Id, string Username, string DisplayName, string PasswordHash, long Status, string RoleName);

    private sealed record SessionRow(
        string SessionToken,
        long UserId,
        string ExpiresAt,
        string LastActivityAt,
        long IsActive,
        long UserStatus,
        string Username,
        string DisplayName,
        string RoleName);
}
