using FilterHub.Application.Abstractions;
using FilterHub.Application.Common;
using FilterHub.Domain.Entities;
using FilterHub.Domain.Enums;
using Microsoft.AspNetCore.Identity;

namespace FilterHub.Application.Users;

public sealed class UserService(
    IUserRepository users,
    IRefreshTokenRepository refreshTokens,
    IUnitOfWork unitOfWork,
    IPasswordHasher<User> passwordHasher,
    TimeProvider clock) : IUserService
{
    public async Task<IReadOnlyList<UserDto>> ListAsync(CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var list = await users.ListAsync(ct);
        return [.. list.Select(u => UserDto.From(u, now))];
    }

    public async Task<UserDto> GetAsync(int id, CancellationToken ct)
    {
        var user = await users.GetByIdAsync(id, ct) ?? throw new NotFoundException($"User {id} was not found.");
        return UserDto.From(user, clock.GetUtcNow());
    }

    public async Task<UserDto> CreateAsync(CreateUserRequest request, CancellationToken ct)
    {
        var email = EmailNormalizer.Normalize(request.Email);
        if (await users.EmailExistsAsync(email, ct))
        {
            throw new ConflictException("A user with this email already exists.");
        }

        var now = clock.GetUtcNow();
        var user = new User
        {
            Name = request.Name.Trim(),
            Email = email,
            Role = request.Role,
            CreatedAt = now,
        };
        user.PasswordHash = passwordHasher.HashPassword(user, request.Password);

        users.Add(user);
        await unitOfWork.SaveChangesAsync(ct);
        return UserDto.From(user, now);
    }

    public async Task<UserDto> UpdateAsync(int id, UpdateUserRequest request, CancellationToken ct)
    {
        var user = await users.GetByIdAsync(id, ct) ?? throw new NotFoundException($"User {id} was not found.");
        var now = clock.GetUtcNow();
        var revokeSessions = false;

        if (request.Name is not null)
        {
            user.Name = request.Name.Trim();
        }

        if (request.Role is { } role && role != user.Role)
        {
            if (user.Role == UserRole.Admin && await users.CountByRoleAsync(UserRole.Admin, ct) <= 1)
            {
                throw new ConflictException("The last Admin cannot be demoted.");
            }

            user.Role = role;
            revokeSessions = true; // the role lives in the access token; force a fresh login
        }

        if (request.Password is not null)
        {
            user.PasswordHash = passwordHasher.HashPassword(user, request.Password);
            revokeSessions = true;
        }

        if (request.Unlock == true)
        {
            user.RegisterSuccessfulLogin();
        }

        if (revokeSessions)
        {
            foreach (var token in await refreshTokens.ListActiveForUserAsync(user.Id, now, ct))
            {
                token.RevokedAt = now;
            }
        }

        await unitOfWork.SaveChangesAsync(ct);
        return UserDto.From(user, now);
    }
}
