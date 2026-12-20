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
        ("GET", "api/admin/products", Access.AdminOrEditor),
        ("GET", "api/admin/products/{id}", Access.AdminOrEditor),
        ("POST", "api/admin/products", Access.AdminOrEditor),
        ("PUT", "api/admin/products/{id}", Access.AdminOrEditor),
        ("DELETE", "api/admin/products/{id}", Access.AdminOrEditor),
        ("POST", "api/admin/categories", Access.AdminOrEditor),
        ("PUT", "api/admin/categories/{id}", Access.AdminOrEditor),
        ("DELETE", "api/admin/categories/{id}", Access.AdminOrEditor),
        ("GET", "api/admin/banners", Access.AdminOrEditor),
        ("POST", "api/admin/banners", Access.AdminOrEditor),
        ("PUT", "api/admin/banners/{id}", Access.AdminOrEditor),
        ("DELETE", "api/admin/banners/{id}", Access.AdminOrEditor),
        ("POST", "api/admin/media", Access.AdminOrEditor),
        ("GET", "api/admin/orders", Access.AdminOrEditor),
        ("PATCH", "api/admin/orders/{id}/status", Access.AdminOrEditor),
        ("GET", "api/admin/settings", Access.AdminOnly),
        ("PUT", "api/admin/settings", Access.AdminOnly),
    ];

    public static TheoryData<string, string> Every() => Data(_ => true);

    public static TheoryData<string, string> AdminOnly() => Data(a => a == Access.AdminOnly);

    public static TheoryData<string, string> AdminOrEditor() => Data(a => a == Access.AdminOrEditor);

    private static TheoryData<string, string> Data(Func<Access, bool> include)
    {
        var data = new TheoryData<string, string>();
        foreach (var route in All.Where(r => include(r.Access)))
        {
            data.Add(route.Method, route.Template);
        }

        return data;
    }

    public static string ToUrl(string template) => "/" + template.Replace("{id}", "1", StringComparison.Ordinal);
}
