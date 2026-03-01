using GymAppManager.Domain.Enums;

namespace GymAppManager.Application.DTOs;

public sealed record LoginRequest(string Username, string Password);

public sealed record AuthResponse(
    string SessionToken,
    long UserId,
    string Username,
    string DisplayName,
    UserRole Role,
    DateTimeOffset ExpiresAt);

public sealed record UserSessionDto(
    string SessionToken,
    long UserId,
    string Username,
    string DisplayName,
    UserRole Role,
    DateTimeOffset ExpiresAt,
    DateTimeOffset LastActivityAt);
