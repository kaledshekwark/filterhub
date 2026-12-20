using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using FilterHub.Api.Auth;
using FilterHub.Application.Auth;
using FilterHub.Domain.Enums;
using FilterHub.Infrastructure.Persistence;
using FilterHub.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace FilterHub.IntegrationTests.Auth;

public class AuthEndpointsTests(ApiFactory factory) : IntegrationTest(factory)
{
    private const string Login = "/api/auth/login";
    private const string Refresh = "/api/auth/refresh";
    private const string Logout = "/api/auth/logout";

    private static string? RefreshCookieValue(HttpResponseMessage response) =>
        response.Headers.TryGetValues("Set-Cookie", out var cookies)
            ? cookies.Where(c => c.StartsWith(RefreshCookie.Name + "=", StringComparison.Ordinal))
                .Select(c => c.Split(';')[0][(RefreshCookie.Name.Length + 1)..])
                .FirstOrDefault()
            : null;

    private static HttpRequestMessage RefreshWithCookie(string token)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, Refresh);
        request.Headers.Add("Cookie", $"{RefreshCookie.Name}={token}");
        return request;
    }

    [Fact]
    public async Task Login_with_valid_credentials_returns_an_access_token_and_a_secure_refresh_cookie()
    {
        var user = await CreateUserAsync(UserRole.Admin);
        var client = CreateClient();

        var response = await client.PostAsJsonAsync(Login, new LoginRequest(user.Email, Password), Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var body = await response.Content.ReadAsStringAsync(Ct);
        body.ShouldNotContain("refreshToken", Case.Insensitive);
        body.ShouldNotContain("passwordHash", Case.Insensitive);

        var auth = (await response.Content.ReadFromJsonAsync<AuthResponse>(Json.Options, Ct)).ShouldNotBeNull();
        auth.AccessToken.Split('.').Length.ShouldBe(3); // a JWT
        auth.User.Role.ShouldBe(UserRole.Admin);
        auth.ExpiresAt.ShouldBeInRange(DateTimeOffset.UtcNow.AddMinutes(14), DateTimeOffset.UtcNow.AddMinutes(16));

        var cookie = response.Headers.GetValues("Set-Cookie").Single(c => c.StartsWith(RefreshCookie.Name, StringComparison.Ordinal)).ToLowerInvariant();
        cookie.ShouldContain("httponly");
        cookie.ShouldContain("secure");
        cookie.ShouldContain("samesite=strict");
        cookie.ShouldContain("path=/api/auth");
    }

    [Fact]
    public async Task Refresh_token_is_stored_hashed_never_raw()
    {
        var user = await CreateUserAsync(UserRole.Editor);
        var client = CreateClient(handleCookies: false);
        var response = await client.PostAsJsonAsync(Login, new LoginRequest(user.Email, Password), Ct);
        var raw = RefreshCookieValue(response).ShouldNotBeNull();

        using var scope = Factory.Services.CreateScope();
        var stored = await scope.ServiceProvider.GetRequiredService<AppDbContext>().RefreshTokens.SingleAsync(Ct);
        stored.TokenHash.ShouldBe(RefreshTokenGenerator.Hash(raw));
        stored.TokenHash.ShouldNotBe(raw);
    }

    [Fact]
    public async Task Login_with_a_wrong_password_returns_401_problem_details()
    {
        var user = await CreateUserAsync(UserRole.Admin);

        var response = await CreateClient().PostAsJsonAsync(Login, new LoginRequest(user.Email, "Wrong-Password-1"), Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        response.Content.Headers.ContentType!.MediaType.ShouldBe("application/problem+json");
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(Ct);
        problem!.Title.ShouldBe("Invalid credentials");
    }

    [Fact]
    public async Task Login_with_an_unknown_email_returns_the_same_401()
    {
        var response = await CreateClient().PostAsJsonAsync(Login, new LoginRequest("nobody@filterhub.test", Password), Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await response.Content.ReadFromJsonAsync<ProblemDetails>(Ct))!.Title.ShouldBe("Invalid credentials");
    }

    [Fact]
    public async Task Five_failed_logins_lock_the_account_with_423_and_retry_after()
    {
        var user = await CreateUserAsync(UserRole.Admin);
        var client = CreateClient();
        for (var i = 0; i < 5; i++)
        {
            (await client.PostAsJsonAsync(Login, new LoginRequest(user.Email, "Wrong-Password-1"), Ct)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        }

        var response = await client.PostAsJsonAsync(Login, new LoginRequest(user.Email, Password), Ct);

        response.StatusCode.ShouldBe((HttpStatusCode)423);
        response.Headers.RetryAfter.ShouldNotBeNull();
        response.Headers.RetryAfter!.Delta!.Value.TotalMinutes.ShouldBeInRange(14, 15);
    }

    [Fact]
    public async Task Login_with_an_invalid_body_returns_400_validation_problem()
    {
        var response = await CreateClient().PostAsJsonAsync(Login, new { email = "not-an-email", password = "" }, Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>(Ct);
        problem!.Errors.Keys.ShouldBe(["email", "password"], ignoreOrder: true);
    }

    [Fact]
    public async Task Login_with_an_unknown_json_property_returns_400()
    {
        var response = await CreateClient().PostAsJsonAsync(Login, new { email = "a@b.test", password = "x", role = "Admin" }, Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Refresh_with_the_cookie_returns_a_new_access_token_and_rotates_the_cookie()
    {
        var user = await CreateUserAsync(UserRole.Editor);
        var client = CreateClient(handleCookies: false);
        var login = await client.PostAsJsonAsync(Login, new LoginRequest(user.Email, Password), Ct);
        var first = RefreshCookieValue(login).ShouldNotBeNull();

        var response = await client.SendAsync(RefreshWithCookie(first), Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var second = RefreshCookieValue(response).ShouldNotBeNull();
        second.ShouldNotBe(first);
        (await response.Content.ReadFromJsonAsync<AuthResponse>(Json.Options, Ct))!.AccessToken.ShouldNotBeNullOrEmpty();

        // The old token is now revoked.
        (await client.SendAsync(RefreshWithCookie(first), Ct)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Refresh_works_with_a_browser_like_cookie_jar()
    {
        var user = await CreateUserAsync(UserRole.Editor);
        var client = CreateClient();
        await LoginAsync(client, user.Email);

        (await client.PostAsync(Refresh, null, Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await client.PostAsync(Refresh, null, Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Reusing_a_rotated_refresh_token_revokes_the_whole_chain()
    {
        var user = await CreateUserAsync(UserRole.Editor);
        var client = CreateClient(handleCookies: false);
        var a = RefreshCookieValue(await client.PostAsJsonAsync(Login, new LoginRequest(user.Email, Password), Ct))!;
        var b = RefreshCookieValue(await client.SendAsync(RefreshWithCookie(a), Ct))!;

        // Stolen token "a" is replayed.
        (await client.SendAsync(RefreshWithCookie(a), Ct)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

        // The legitimate holder's newer token "b" is dead too.
        (await client.SendAsync(RefreshWithCookie(b), Ct)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Refresh_without_a_cookie_returns_401()
    {
        var response = await CreateClient().PostAsync(Refresh, null, Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Logout_revokes_the_refresh_token_and_clears_the_cookie()
    {
        var user = await CreateUserAsync(UserRole.Admin);
        var client = CreateClient(handleCookies: false);
        var login = await client.PostAsJsonAsync(Login, new LoginRequest(user.Email, Password), Ct);
        var token = RefreshCookieValue(login)!;
        var auth = (await login.Content.ReadFromJsonAsync<AuthResponse>(Json.Options, Ct))!;

        var request = new HttpRequestMessage(HttpMethod.Post, Logout);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", auth.AccessToken);
        request.Headers.Add("Cookie", $"{RefreshCookie.Name}={token}");
        var response = await client.SendAsync(request, Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        response.Headers.GetValues("Set-Cookie").ShouldContain(c => c.StartsWith(RefreshCookie.Name + "=;", StringComparison.Ordinal));
        (await client.SendAsync(RefreshWithCookie(token), Ct)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Logout_without_an_access_token_returns_401()
    {
        var response = await CreateClient().PostAsync(Logout, null, Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }
}
