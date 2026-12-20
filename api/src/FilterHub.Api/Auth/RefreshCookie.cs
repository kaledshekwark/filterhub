namespace FilterHub.Api.Auth;

/// <summary>
/// The refresh token travels only in this cookie: HttpOnly (no JavaScript access), Secure, SameSite=Strict
/// (not sent on cross-site requests, which blocks CSRF) and scoped to /api/auth so no other route ever sees it.
/// </summary>
public static class RefreshCookie
{
    public const string Name = "filterhub_refresh";
    public const string Path = "/api/auth";

    public static void Set(HttpResponse response, string token, DateTimeOffset expiresAt) =>
        response.Cookies.Append(Name, token, Options(expiresAt));

    public static void Clear(HttpResponse response) =>
        response.Cookies.Delete(Name, Options(null));

    public static string? Read(HttpRequest request) => request.Cookies[Name];

    private static CookieOptions Options(DateTimeOffset? expiresAt) => new()
    {
        HttpOnly = true,
        Secure = true,
        SameSite = SameSiteMode.Strict,
        Path = Path,
        Expires = expiresAt,
        IsEssential = true,
    };
}
