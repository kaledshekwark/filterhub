using FilterHub.Domain.Entities;
using FilterHub.Domain.Enums;

namespace FilterHub.Application.Users;

/// <summary>Public view of a user. Never carries the password hash or refresh tokens.</summary>
public sealed record UserDto(int Id, string Name, string Email, UserRole Role, bool IsLockedOut, DateTimeOffset CreatedAt)
{
    public static UserDto From(User user, DateTimeOffset now) =>
        new(user.Id, user.Name, user.Email, user.Role, user.IsLockedOut(now), user.CreatedAt);
}

public sealed record CreateUserRequest(string Name, string Email, string Password, UserRole Role);

/// <summary>Partial update: only the fields that are not null change.</summary>
public sealed record UpdateUserRequest(string? Name, UserRole? Role, string? Password, bool? Unlock);
