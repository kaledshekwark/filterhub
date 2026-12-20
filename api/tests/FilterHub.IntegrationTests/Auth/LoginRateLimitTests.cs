using System.Net;
using System.Net.Http.Json;
using FilterHub.Application.Auth;
using FilterHub.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using Shouldly;

namespace FilterHub.IntegrationTests.Auth;

/// <summary>The same API with a login limit of 3 per minute, to prove the limiter is wired to the login route.</summary>
public sealed class LowRateLimitApiFactory : ApiFactory
{
    protected override int LoginPermitLimit => 3;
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
}
