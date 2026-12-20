namespace FilterHub.Api.Auth;

public static class Policies
{
    public const string AdminOnly = nameof(AdminOnly);
    public const string AdminOrEditor = nameof(AdminOrEditor);
}

public static class AppClaims
{
    public const string Subject = "sub";
    public const string Email = "email";
    public const string Role = "role";
}
