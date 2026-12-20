using System.Net;
using System.Text.Json;
using FilterHub.IntegrationTests.Infrastructure;
using Shouldly;

namespace FilterHub.IntegrationTests.Platform;

public class PlatformTests(ApiFactory factory) : IntegrationTest(factory)
{
    [Fact]
    public async Task Health_reports_healthy_with_a_database_check()
    {
        var response = await CreateClient().GetAsync("/health", Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct));
        json.RootElement.GetProperty("status").GetString().ShouldBe("Healthy");
        var check = json.RootElement.GetProperty("checks").EnumerateArray().ShouldHaveSingleItem();
        check.GetProperty("name").GetString().ShouldBe("database");
    }

    [Fact]
    public async Task OpenApi_document_has_the_bearer_scheme_routes_and_dtos()
    {
        var response = await CreateClient().GetAsync("/openapi/v1.json", Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct));
        var root = json.RootElement;

        root.GetProperty("components").GetProperty("securitySchemes").GetProperty("Bearer").GetProperty("scheme").GetString().ShouldBe("bearer");

        var paths = root.GetProperty("paths");
        foreach (var path in new[] { "/api/auth/login", "/api/auth/refresh", "/api/auth/logout", "/api/admin/users", "/api/admin/users/{id}" })
        {
            paths.TryGetProperty(path, out _).ShouldBeTrue($"missing path {path}");
        }

        paths.GetProperty("/api/admin/users").GetProperty("get").TryGetProperty("security", out _).ShouldBeTrue();
        paths.GetProperty("/api/auth/login").GetProperty("post").TryGetProperty("security", out _).ShouldBeFalse();

        paths.GetProperty("/api/admin/media").GetProperty("post").GetProperty("requestBody").GetProperty("content")
            .EnumerateObject().ShouldHaveSingleItem().Name.ShouldBe("multipart/form-data");

        var schemas = root.GetProperty("components").GetProperty("schemas");
        foreach (var schema in new[] { "LoginRequest", "AuthResponse", "UserDto", "CreateUserRequest", "UpdateUserRequest", "ProblemDetails" })
        {
            schemas.TryGetProperty(schema, out _).ShouldBeTrue($"missing schema {schema}");
        }
    }

    [Fact]
    public async Task Swagger_ui_is_served_at_docs()
    {
        var response = await CreateClient().GetAsync("/docs/index.html", Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await response.Content.ReadAsStringAsync(Ct)).ShouldContain("swagger-ui");
    }

    [Fact]
    public async Task Responses_carry_security_headers()
    {
        var response = await CreateClient().GetAsync("/health", Ct);

        response.Headers.GetValues("X-Content-Type-Options").ShouldBe(["nosniff"]);
        response.Headers.GetValues("X-Frame-Options").ShouldBe(["DENY"]);
        response.Headers.GetValues("Referrer-Policy").ShouldBe(["no-referrer"]);
        response.Headers.GetValues("Content-Security-Policy").Single().ShouldContain("default-src 'none'");
    }

    [Fact]
    public async Task Unknown_routes_return_problem_details()
    {
        var response = await CreateClient().GetAsync("/api/does-not-exist", Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        response.Content.Headers.ContentType!.MediaType.ShouldBe("application/problem+json");
    }
}
