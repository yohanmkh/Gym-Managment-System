using GymAppManager.Domain.Enums;

namespace GymAppManager.Application.DTOs;

public sealed record UserDto(
    long Id,
    string Username,
    string DisplayName,
    UserRole Role,
    AccountStatus Status,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

public sealed record CreateUserRequest(string Username, string DisplayName, string Password, UserRole Role);

public sealed record UpdateUserRequest(long UserId, string DisplayName, UserRole Role);

public sealed record ChangePasswordRequest(long UserId, string NewPassword);
