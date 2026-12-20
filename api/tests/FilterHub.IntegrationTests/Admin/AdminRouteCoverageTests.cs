using System.Net;
using System.Net.Http.Headers;
using System.Text;
using FilterHub.Domain.Enums;
using FilterHub.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Mvc.ApiExplorer;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace FilterHub.IntegrationTests.Admin;

public class AdminRouteCoverageTests(ApiFactory factory) : IntegrationTest(factory)
{
    private static HttpRequestMessage Request(string method, string template) =>
        new(new HttpMethod(method), AdminRoutes.ToUrl(template))
        {
            Content = method is "POST" or "PUT" or "PATCH" ? new StringContent("{}", Encoding.UTF8, "application/json") : null,
        };

    [Fact]
    public void Every_admin_route_in_the_api_is_listed_for_rejection_tests()
    {
        var provider = Factory.Services.GetRequiredService<IApiDescriptionGroupCollectionProvider>();
        var actual = provider.ApiDescriptionGroups.Items
            .SelectMany(g => g.Items)
            .Where(d => d.RelativePath!.StartsWith("api/admin", StringComparison.OrdinalIgnoreCase))
            .Select(d => $"{d.HttpMethod} {d.RelativePath}")
            .Order()
            .ToList();

        actual.ShouldNotBeEmpty();
        actual.ShouldBe(AdminRoutes.All.Select(r => $"{r.Method} {r.Template}").Order().ToList());
    }

    [Theory]
    [MemberData(nameof(AdminRoutes.Every), MemberType = typeof(AdminRoutes))]
    public async Task Anonymous_callers_get_401(string method, string template)
    {
        var response = await CreateClient().SendAsync(Request(method, template), Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Theory]
    [MemberData(nameof(AdminRoutes.Every), MemberType = typeof(AdminRoutes))]
    public async Task Invalid_tokens_get_401(string method, string template)
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "eyJhbGciOiJIUzI1NiJ9.e30.invalid-signature");

        var response = await client.SendAsync(Request(method, template), Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Theory]
    [MemberData(nameof(AdminRoutes.AdminOnly), MemberType = typeof(AdminRoutes))]
    public async Task Editors_get_403_on_admin_only_routes(string method, string template)
    {
        var client = await ClientForAsync(UserRole.Editor);

        var response = await client.SendAsync(Request(method, template), Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }
    [Theory]
    [MemberData(nameof(AdminRoutes.AdminOrEditor), MemberType = typeof(AdminRoutes))]
    public async Task Editors_are_let_through_on_shared_routes(string method, string template)
    {
        var client = await ClientForAsync(UserRole.Editor);

        var response = await client.SendAsync(Request(method, template), Ct);

        // The empty body or missing row may still be refused, but not for lack of rights, and never with a crash.
        response.StatusCode.ShouldNotBe(HttpStatusCode.Unauthorized);
        response.StatusCode.ShouldNotBe(HttpStatusCode.Forbidden);
        ((int)response.StatusCode).ShouldBeLessThan(500);
    }
}
