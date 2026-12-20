using FilterHub.Application.Common;
using FilterHub.Application.Users;
using FilterHub.Domain.Entities;
using FilterHub.Domain.Enums;
using FilterHub.UnitTests.Fakes;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Time.Testing;
using Shouldly;

namespace FilterHub.UnitTests.Users;

public class UserServiceTests
{
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 12, 20, 10, 0, 0, TimeSpan.Zero));
    private readonly InMemoryStore _store = new();
    private readonly PasswordHasher<User> _hasher = new();
    private readonly UserService _sut;

    public UserServiceTests() => _sut = new UserService(_store, _store, _store, _hasher, _clock);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private Task<UserDto> Create(string email, UserRole role = UserRole.Editor) =>
        _sut.CreateAsync(new CreateUserRequest("Someone", email, "Password-123", role), Ct);

    [Fact]
    public async Task Create_hashes_the_password_and_normalises_the_email()
    {
        var dto = await Create(" New.Editor@FilterHub.test ");

        dto.Email.ShouldBe("new.editor@filterhub.test");
        var user = _store.Users.Single();
        user.PasswordHash.ShouldNotBe("Password-123");
        _hasher.VerifyHashedPassword(user, user.PasswordHash, "Password-123").ShouldBe(PasswordVerificationResult.Success);
    }

    [Fact]
    public async Task Create_rejects_a_duplicate_email()
    {
        await Create("editor@filterhub.test");

        await Should.ThrowAsync<ConflictException>(() => Create("EDITOR@filterhub.test"));
    }

    [Fact]
    public async Task The_last_admin_cannot_be_demoted()
    {
        var admin = await Create("admin@filterhub.test", UserRole.Admin);

        await Should.ThrowAsync<ConflictException>(() =>
            _sut.UpdateAsync(admin.Id, new UpdateUserRequest(null, UserRole.Editor, null, null), Ct));
    }

    [Fact]
    public async Task An_admin_can_be_demoted_when_another_admin_exists()
    {
        var first = await Create("admin1@filterhub.test", UserRole.Admin);
        await Create("admin2@filterhub.test", UserRole.Admin);

        var updated = await _sut.UpdateAsync(first.Id, new UpdateUserRequest(null, UserRole.Editor, null, null), Ct);

        updated.Role.ShouldBe(UserRole.Editor);
    }

    [Fact]
    public async Task Password_change_revokes_all_active_refresh_tokens()
    {
        var dto = await Create("editor@filterhub.test");
        _store.Tokens.Add(new RefreshToken { UserId = dto.Id, TokenHash = "A", ExpiresAt = _clock.GetUtcNow().AddDays(7) });
        _store.Tokens.Add(new RefreshToken { UserId = dto.Id, TokenHash = "B", ExpiresAt = _clock.GetUtcNow().AddDays(7) });

        await _sut.UpdateAsync(dto.Id, new UpdateUserRequest(null, null, "New-Password-1", null), Ct);

        _store.Tokens.ShouldAllBe(t => t.RevokedAt == _clock.GetUtcNow());
    }

    [Fact]
    public async Task Unlock_clears_the_lockout()
    {
        var dto = await Create("editor@filterhub.test");
        _store.Users.Single().LockedUntil = _clock.GetUtcNow().AddMinutes(10);

        var updated = await _sut.UpdateAsync(dto.Id, new UpdateUserRequest(null, null, null, true), Ct);

        updated.IsLockedOut.ShouldBeFalse();
    }

    [Fact]
    public async Task Updating_a_missing_user_is_not_found()
    {
        await Should.ThrowAsync<NotFoundException>(() => _sut.UpdateAsync(99, new UpdateUserRequest("x", null, null, null), Ct));
    }
}
