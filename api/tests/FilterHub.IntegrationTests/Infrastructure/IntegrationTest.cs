using System.Net.Http.Headers;
using System.Net.Http.Json;
using FilterHub.Application.Auth;
using FilterHub.Domain.Entities;
using FilterHub.Domain.Enums;
using FilterHub.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace FilterHub.IntegrationTests.Infrastructure;

/// <summary>Base class: empties the database before each test and offers user and token helpers.</summary>
[Collection(ApiTestGroup.Name)]
public abstract class IntegrationTest(ApiFactory factory) : IAsyncLifetime
{
    public const string Password = "Test-Password-1";

    protected ApiFactory Factory { get; } = factory;

    protected static CancellationToken Ct => TestContext.Current.CancellationToken;

    public virtual async ValueTask InitializeAsync() => await Factory.ResetDatabaseAsync();

    public ValueTask DisposeAsync()
    {
        GC.SuppressFinalize(this);
        return ValueTask.CompletedTask;
    }

    /// <summary>An HTTPS client (the refresh cookie is Secure) that keeps cookies like a browser.</summary>
    protected HttpClient CreateClient(bool handleCookies = true) =>
        Factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            HandleCookies = handleCookies,
            AllowAutoRedirect = false,
        });

    protected async Task<User> CreateUserAsync(UserRole role, string? email = null, string password = Password)
    {
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher<User>>();

        var user = new User
        {
            Name = $"Test {role}",
            Email = email ?? $"{role.ToString().ToLowerInvariant()}-{Guid.NewGuid():N}@filterhub.test",
            Role = role,
            CreatedAt = DateTimeOffset.UtcNow,
        };
        user.PasswordHash = hasher.HashPassword(user, password);
        db.Users.Add(user);
        await db.SaveChangesAsync(Ct);
        return user;
    }

    /// <summary>Saves rows directly, for tests that need data but do not test how it is created.</summary>
    protected async Task SaveAsync(params object[] entities)
    {
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.AddRange(entities);
        await db.SaveChangesAsync(Ct);
    }

    protected static async Task<T> ReadAsync<T>(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<T>(Json.Options, Ct))!;

    protected static async Task<AuthResponse> LoginAsync(HttpClient client, string email, string password = Password)
    {
        var response = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest(email, password), Ct);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<AuthResponse>(Json.Options, Ct)).ShouldNotBeNull();
    }

    /// <summary>A client already signed in as a new user with the given role.</summary>
    protected async Task<HttpClient> ClientForAsync(UserRole role)
    {
        var user = await CreateUserAsync(role);
        var client = CreateClient();
        var auth = await LoginAsync(client, user.Email);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.AccessToken);
        return client;
    }
}
