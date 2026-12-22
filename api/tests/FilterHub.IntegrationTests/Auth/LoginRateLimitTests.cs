using System.Net;
using System.Net.Http.Json;
using FilterHub.Application.Auth;
using FilterHub.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using Shouldly;

namespace FilterHub.IntegrationTests.Auth;

/// <summary>The same API with limits of 3 per minute, to prove the limiters are wired to the login and order routes.</summary>
public sealed class LowRateLimitApiFactory : ApiFactory
{
    protected override int PermitLimit => 3;
}

// Same collection as every other test: collections run one at a time, so the shared database is never used concurrently.
[Collection(ApiTestGroup.Name)]
public class LoginRateLimitTests(LowRateLimitApiFactory factory) : IClassFixture<LowRateLimitApiFactory>
{
    [Fact]
    public async Task Login_is_rate_limited_with_429_problem_details()
    {
        var ct = TestContext.Current.CancellationToken;
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
        var request = new LoginRequest("nobody@filterhub.test", "Wrong-Password-1");

        for (var i = 0; i < 3; i++)
        {
            (await client.PostAsJsonAsync("/api/auth/login", request, ct)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        }

        var limited = await client.PostAsJsonAsync("/api/auth/login", request, ct);
        limited.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        limited.Content.Headers.ContentType!.MediaType.ShouldBe("application/problem+json");
    }

    [Fact]
    public async Task Orders_are_rate_limited_with_429()
    {
        var ct = TestContext.Current.CancellationToken;
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });

        for (var i = 0; i < 3; i++)
        {
            (await client.PostAsJsonAsync("/api/orders", new { }, ct)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        }

        (await client.PostAsJsonAsync("/api/orders", new { }, ct)).StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
    }
}
