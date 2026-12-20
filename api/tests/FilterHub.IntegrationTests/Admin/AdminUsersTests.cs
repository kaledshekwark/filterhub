using System.Net;
using System.Net.Http.Json;
using FilterHub.Application.Users;
using FilterHub.Domain.Enums;
using FilterHub.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Mvc;
using Shouldly;

namespace FilterHub.IntegrationTests.Admin;

public class AdminUsersTests(ApiFactory factory) : IntegrationTest(factory)
{
    private const string Users = "/api/admin/users";

    [Fact]
    public async Task Admin_lists_users_without_password_hashes()
    {
        var admin = await ClientForAsync(UserRole.Admin);
        await CreateUserAsync(UserRole.Editor, "editor@filterhub.test");

        var response = await admin.GetAsync(Users, Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var body = await response.Content.ReadAsStringAsync(Ct);
        body.ShouldNotContain("passwordHash", Case.Insensitive);
        body.ShouldNotContain("refreshToken", Case.Insensitive);
        var users = await response.Content.ReadFromJsonAsync<List<UserDto>>(Json.Options, Ct);
        users!.Select(u => u.Email).ShouldContain("editor@filterhub.test");
    }

    [Fact]
    public async Task Admin_creates_an_editor_who_can_then_log_in()
    {
        var admin = await ClientForAsync(UserRole.Admin);

        var response = await admin.PostAsJsonAsync(Users, new CreateUserRequest("New Editor", "New.Editor@FilterHub.test", "Editor-Pass-1", UserRole.Editor), Json.Options, Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        response.Headers.Location.ShouldNotBeNull();
        var created = (await response.Content.ReadFromJsonAsync<UserDto>(Json.Options, Ct))!;
        created.Email.ShouldBe("new.editor@filterhub.test");
        created.Role.ShouldBe(UserRole.Editor);

        var login = await LoginAsync(CreateClient(), "new.editor@filterhub.test", "Editor-Pass-1");
        login.User.Role.ShouldBe(UserRole.Editor);
    }

    [Fact]
    public async Task Creating_a_duplicate_email_returns_409()
    {
        var admin = await ClientForAsync(UserRole.Admin);
        await CreateUserAsync(UserRole.Editor, "taken@filterhub.test");

        var response = await admin.PostAsJsonAsync(Users, new CreateUserRequest("Dup", "taken@filterhub.test", "Editor-Pass-1", UserRole.Editor), Json.Options, Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Creating_with_a_weak_password_returns_400_with_the_field()
    {
        var admin = await ClientForAsync(UserRole.Admin);

        var response = await admin.PostAsJsonAsync(Users, new CreateUserRequest("Weak", "weak@filterhub.test", "short", UserRole.Editor), Json.Options, Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await response.Content.ReadFromJsonAsync<ValidationProblemDetails>(Ct))!.Errors.ShouldContainKey("password");
    }

    [Fact]
    public async Task Admin_promotes_an_editor()
    {
        var admin = await ClientForAsync(UserRole.Admin);
        var editor = await CreateUserAsync(UserRole.Editor);

        var response = await admin.PatchAsJsonAsync($"{Users}/{editor.Id}", new UpdateUserRequest(null, UserRole.Admin, null, null), Json.Options, Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await response.Content.ReadFromJsonAsync<UserDto>(Json.Options, Ct))!.Role.ShouldBe(UserRole.Admin);
    }

    [Fact]
    public async Task Password_change_ends_the_users_sessions()
    {
        var admin = await ClientForAsync(UserRole.Admin);
        var editor = await CreateUserAsync(UserRole.Editor);
        var editorClient = CreateClient();
        await LoginAsync(editorClient, editor.Email);

        (await admin.PatchAsJsonAsync($"{Users}/{editor.Id}", new UpdateUserRequest(null, null, "Brand-New-Pass-1", null), Json.Options, Ct))
            .StatusCode.ShouldBe(HttpStatusCode.OK);

        (await editorClient.PostAsync("/api/auth/refresh", null, Ct)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Getting_a_missing_user_returns_404_problem_details()
    {
        var admin = await ClientForAsync(UserRole.Admin);

        var response = await admin.GetAsync($"{Users}/999999", Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        response.Content.Headers.ContentType!.MediaType.ShouldBe("application/problem+json");
    }
}
