using FilterHub.Application.Auth;
using FilterHub.Application.Common;
using FilterHub.Domain.Entities;
using FilterHub.Domain.Enums;
using FilterHub.UnitTests.Fakes;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using Shouldly;

namespace FilterHub.UnitTests.Auth;

public class AuthServiceTests
{
    private const string Email = "admin@filterhub.test";
    private const string Password = "Correct-Horse-1";

    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 12, 20, 10, 0, 0, TimeSpan.Zero));
    private readonly InMemoryStore _store = new();
    private readonly AuthService _sut;
    private readonly User _user;

    public AuthServiceTests()
    {
        var hasher = new PasswordHasher<User>();
        _user = new User { Id = 1, Name = "Admin", Email = Email, Role = UserRole.Admin };
        _user.PasswordHash = hasher.HashPassword(_user, Password);
        _store.Users.Add(_user);

        _sut = new AuthService(_store, _store, _store, hasher, new FakeAccessTokenIssuer(_clock),
            Options.Create(new AuthOptions { RefreshTokenDays = 7 }), _clock);
    }

    private Task<AuthResult> Login(string password = Password, string email = Email) =>
        _sut.LoginAsync(new LoginRequest(email, password), TestContext.Current.CancellationToken);

    private Task<AuthResult> Refresh(string token) => _sut.RefreshAsync(token, TestContext.Current.CancellationToken);

    private RefreshToken Stored(string rawToken) => _store.Tokens.Single(t => t.TokenHash == RefreshTokenGenerator.Hash(rawToken));

    [Fact]
    public async Task Login_returns_tokens_and_stores_only_the_refresh_token_hash()
    {
        var result = await Login();

        result.Response.AccessToken.ShouldNotBeNullOrEmpty();
        result.Response.User.Email.ShouldBe(Email);
        result.RefreshTokenExpiresAt.ShouldBe(_clock.GetUtcNow().AddDays(7));

        var stored = _store.Tokens.ShouldHaveSingleItem();
        stored.TokenHash.ShouldBe(RefreshTokenGenerator.Hash(result.RefreshToken));
        stored.TokenHash.ShouldNotBe(result.RefreshToken);
    }

    [Fact]
    public async Task Login_normalises_the_email()
    {
        var result = await Login(email: "  ADMIN@FilterHub.test ");

        result.Response.User.Id.ShouldBe(_user.Id);
    }

    [Fact]
    public async Task Unknown_email_is_rejected_like_a_wrong_password()
    {
        await Should.ThrowAsync<InvalidCredentialsException>(() => Login(email: "nobody@filterhub.test"));
    }

    [Fact]
    public async Task Wrong_password_is_rejected_and_counted()
    {
        await Should.ThrowAsync<InvalidCredentialsException>(() => Login("wrong-password"));

        _user.FailedLogins.ShouldBe(1);
        _store.Tokens.ShouldBeEmpty();
    }

    [Fact]
    public async Task Five_wrong_passwords_lock_the_account_even_for_the_right_password()
    {
        for (var i = 0; i < 5; i++)
        {
            await Should.ThrowAsync<InvalidCredentialsException>(() => Login("wrong-password"));
        }

        var locked = await Should.ThrowAsync<AccountLockedException>(() => Login());
        locked.LockedUntil.ShouldBe(_clock.GetUtcNow().AddMinutes(15));
    }

    [Fact]
    public async Task Lock_expires_after_fifteen_minutes()
    {
        for (var i = 0; i < 5; i++)
        {
            await Should.ThrowAsync<InvalidCredentialsException>(() => Login("wrong-password"));
        }

        _clock.Advance(TimeSpan.FromMinutes(15));

        var result = await Login();
        result.Response.User.IsLockedOut.ShouldBeFalse();
        _user.FailedLogins.ShouldBe(0);
    }

    [Fact]
    public async Task Successful_login_resets_the_failure_counter()
    {
        await Should.ThrowAsync<InvalidCredentialsException>(() => Login("wrong-password"));
        await Login();

        _user.FailedLogins.ShouldBe(0);
    }

    [Fact]
    public async Task Refresh_rotates_the_token_and_revokes_the_old_one()
    {
        var first = await Login();
        _clock.Advance(TimeSpan.FromMinutes(20));

        var second = await Refresh(first.RefreshToken);

        second.RefreshToken.ShouldNotBe(first.RefreshToken);
        second.Response.AccessToken.ShouldNotBe(first.Response.AccessToken);

        var old = Stored(first.RefreshToken);
        old.RevokedAt.ShouldBe(_clock.GetUtcNow());
        old.ReplacedByTokenHash.ShouldBe(RefreshTokenGenerator.Hash(second.RefreshToken));
        Stored(second.RefreshToken).IsActive(_clock.GetUtcNow()).ShouldBeTrue();
    }

    [Fact]
    public async Task Reusing_a_rotated_token_revokes_the_whole_chain()
    {
        var a = await Login();
        var b = await Refresh(a.RefreshToken);
        var c = await Refresh(b.RefreshToken);

        // An attacker replays the stolen first token.
        await Should.ThrowAsync<InvalidRefreshTokenException>(() => Refresh(a.RefreshToken));

        Stored(c.RefreshToken).IsRevoked.ShouldBeTrue();
        await Should.ThrowAsync<InvalidRefreshTokenException>(() => Refresh(c.RefreshToken));
    }

    [Fact]
    public async Task Reuse_detection_does_not_touch_other_sessions()
    {
        var laptop = await Login();
        var phone = await Login();
        await Refresh(laptop.RefreshToken);

        await Should.ThrowAsync<InvalidRefreshTokenException>(() => Refresh(laptop.RefreshToken));

        Stored(phone.RefreshToken).IsActive(_clock.GetUtcNow()).ShouldBeTrue();
    }

    [Fact]
    public async Task Expired_refresh_token_is_rejected()
    {
        var result = await Login();
        _clock.Advance(TimeSpan.FromDays(7));

        await Should.ThrowAsync<InvalidRefreshTokenException>(() => Refresh(result.RefreshToken));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not-a-real-token")]
    public async Task Missing_or_unknown_refresh_token_is_rejected(string? token)
    {
        await Should.ThrowAsync<InvalidRefreshTokenException>(() => _sut.RefreshAsync(token, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Logout_revokes_the_refresh_token()
    {
        var result = await Login();

        await _sut.LogoutAsync(result.RefreshToken, TestContext.Current.CancellationToken);

        Stored(result.RefreshToken).IsRevoked.ShouldBeTrue();
        await Should.ThrowAsync<InvalidRefreshTokenException>(() => Refresh(result.RefreshToken));
    }
}
