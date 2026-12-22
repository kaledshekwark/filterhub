using System.Net;
using System.Net.Http.Json;
using FilterHub.Application.Auth;
using FilterHub.Domain.Entities;
using FilterHub.Domain.Enums;
using FilterHub.Infrastructure.Persistence;
using FilterHub.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace FilterHub.IntegrationTests.Persistence;

public class DevelopmentPasswordResetTests(ApiFactory factory) : IntegrationTest(factory)
{
    private const string AdminEmail = "admin@filterhub.test";
    private const string EditorEmail = "editor@filterhub.test";

    [Fact]
    public async Task Reset_replaces_both_passwords_and_clears_the_lockout()
    {
        await CreateUserAsync(UserRole.Admin, AdminEmail);
        await CreateUserAsync(UserRole.Editor, EditorEmail);
        var client = CreateClient();
        for (var i = 0; i < User.MaxFailedLogins; i++)
        {
            await StatusOfLoginAsync(client, AdminEmail, "Wrong-Password-1");
        }

        (await StatusOfLoginAsync(client, AdminEmail, Password)).ShouldNotBe(HttpStatusCode.OK); // locked

        await ResetAsync("New-Admin-1", "New-Editor-1");

        (await StatusOfLoginAsync(client, AdminEmail, "New-Admin-1")).ShouldBe(HttpStatusCode.OK);
        (await StatusOfLoginAsync(client, EditorEmail, "New-Editor-1")).ShouldBe(HttpStatusCode.OK);
        (await StatusOfLoginAsync(client, EditorEmail, Password)).ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task An_invalid_password_changes_neither_account()
    {
        await CreateUserAsync(UserRole.Admin, AdminEmail);
        await CreateUserAsync(UserRole.Editor, EditorEmail);

        await Should.ThrowAsync<InvalidOperationException>(() => ResetAsync("New-Admin-1", "short"));

        var client = CreateClient();
        (await StatusOfLoginAsync(client, AdminEmail, Password)).ShouldBe(HttpStatusCode.OK);
        (await StatusOfLoginAsync(client, EditorEmail, Password)).ShouldBe(HttpStatusCode.OK);
    }

    private async Task ResetAsync(string adminPassword, string editorPassword)
    {
        await using var app = Factory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("Seed:AdminEmail", AdminEmail);
            builder.UseSetting("Seed:AdminPassword", adminPassword);
            builder.UseSetting("Seed:EditorEmail", EditorEmail);
            builder.UseSetting("Seed:EditorPassword", editorPassword);
        });
        using var scope = app.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<DevelopmentSeeder>().ResetPasswordsAsync(Ct);
    }

    private static async Task<HttpStatusCode> StatusOfLoginAsync(HttpClient client, string email, string password) =>
        (await client.PostAsJsonAsync("/api/auth/login", new LoginRequest(email, password), Ct)).StatusCode;
}
