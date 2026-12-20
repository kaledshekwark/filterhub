using FilterHub.Application.Abstractions;
using FilterHub.Application.Common;
using FilterHub.Application.Users;
using FilterHub.Domain.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace FilterHub.Application.Auth;

public sealed class AuthService(
    IUserRepository users,
    IRefreshTokenRepository refreshTokens,
    IUnitOfWork unitOfWork,
    IPasswordHasher<User> passwordHasher,
    IAccessTokenIssuer accessTokenIssuer,
    IOptions<AuthOptions> options,
    TimeProvider clock) : IAuthService
{
    // Verified when the email is unknown so that response time does not reveal which emails exist.
    private static readonly Lazy<string> DummyHash =
        new(() => new PasswordHasher<User>().HashPassword(new User(), "dummy-password-for-timing"));

    public async Task<AuthResult> LoginAsync(LoginRequest request, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var user = await users.GetByEmailAsync(EmailNormalizer.Normalize(request.Email), ct);
        if (user is null)
        {
            passwordHasher.VerifyHashedPassword(new User(), DummyHash.Value, request.Password);
            throw new InvalidCredentialsException();
        }

        if (user.IsLockedOut(now))
        {
            throw new AccountLockedException(user.LockedUntil!.Value);
        }

        var verification = passwordHasher.VerifyHashedPassword(user, user.PasswordHash, request.Password);
        if (verification == PasswordVerificationResult.Failed)
        {
            user.RegisterFailedLogin(now);
            await unitOfWork.SaveChangesAsync(ct);
            throw new InvalidCredentialsException();
        }

        if (verification == PasswordVerificationResult.SuccessRehashNeeded)
        {
            user.PasswordHash = passwordHasher.HashPassword(user, request.Password);
        }

        user.RegisterSuccessfulLogin();
        var result = IssueTokens(user, now);
        await unitOfWork.SaveChangesAsync(ct);
        return result;
    }

    public async Task<AuthResult> RefreshAsync(string? refreshToken, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var stored = await FindAsync(refreshToken, ct) ?? throw new InvalidRefreshTokenException();

        if (stored.IsRevoked)
        {
            // A revoked token came back: either it was stolen or the client replayed it.
            // Revoke every token issued after it so the thief's copy dies too.
            await RevokeDescendantsAsync(stored, now, ct);
            await unitOfWork.SaveChangesAsync(ct);
            throw new InvalidRefreshTokenException();
        }

        if (stored.IsExpired(now))
        {
            throw new InvalidRefreshTokenException();
        }

        var result = IssueTokens(stored.User, now);
        stored.RevokedAt = now;
        stored.ReplacedByTokenHash = RefreshTokenGenerator.Hash(result.RefreshToken);
        await unitOfWork.SaveChangesAsync(ct);
        return result;
    }

    public async Task LogoutAsync(string? refreshToken, CancellationToken ct)
    {
        var stored = await FindAsync(refreshToken, ct);
        if (stored is null || stored.IsRevoked)
        {
            return;
        }

        stored.RevokedAt = clock.GetUtcNow();
        await unitOfWork.SaveChangesAsync(ct);
    }

    private async Task<RefreshToken?> FindAsync(string? refreshToken, CancellationToken ct) =>
        string.IsNullOrWhiteSpace(refreshToken)
            ? null
            : await refreshTokens.GetByHashAsync(RefreshTokenGenerator.Hash(refreshToken), ct);

    private async Task RevokeDescendantsAsync(RefreshToken token, DateTimeOffset now, CancellationToken ct)
    {
        var nextHash = token.ReplacedByTokenHash;
        while (nextHash is not null)
        {
            var next = await refreshTokens.GetByHashAsync(nextHash, ct);
            if (next is null)
            {
                break;
            }

            next.RevokedAt ??= now;
            nextHash = next.ReplacedByTokenHash;
        }
    }

    private AuthResult IssueTokens(User user, DateTimeOffset now)
    {
        var access = accessTokenIssuer.Issue(user);
        var raw = RefreshTokenGenerator.NewToken();
        var expiresAt = now.AddDays(options.Value.RefreshTokenDays);

        refreshTokens.Add(new RefreshToken
        {
            UserId = user.Id,
            User = user,
            TokenHash = RefreshTokenGenerator.Hash(raw),
            CreatedAt = now,
            ExpiresAt = expiresAt,
        });

        return new AuthResult(new AuthResponse(access.Value, access.ExpiresAt, UserDto.From(user, now)), raw, expiresAt);
    }
}
