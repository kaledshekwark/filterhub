namespace FilterHub.IntegrationTests.Admin;

/// <summary>
/// Every admin route and the role it requires. <see cref="AdminRouteCoverageTests"/> fails if a route exists
/// in the API but not here, so a new admin endpoint cannot ship without its rejection tests.
/// </summary>
public static class AdminRoutes
{
    public enum Access { AdminOnly, AdminOrEditor }

    public static readonly (string Method, string Template, Access Access)[] All =
    [
        ("GET", "api/admin/users", Access.AdminOnly),
        ("GET", "api/admin/users/{id}", Access.AdminOnly),
        ("POST", "api/admin/users", Access.AdminOnly),
        ("PATCH", "api/admin/users/{id}", Access.AdminOnly),
    ];

    public static TheoryData<string, string> Every()
    {
        var data = new TheoryData<string, string>();
        foreach (var route in All)
        {
            data.Add(route.Method, route.Template);
        }

        return data;
    }

    public static TheoryData<string, string> AdminOnly()
    {
        var data = new TheoryData<string, string>();
        foreach (var route in All.Where(r => r.Access == Access.AdminOnly))
        {
            data.Add(route.Method, route.Template);
        }

        return data;
    }

    public static string ToUrl(string template) => "/" + template.Replace("{id}", "1", StringComparison.Ordinal);
}
