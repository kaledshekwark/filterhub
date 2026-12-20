using FilterHub.Application.Users;

namespace FilterHub.Application.Auth;

public sealed record LoginRequest(string Email, string Password);

/// <summary>What the client receives after login or refresh. The refresh token is never in the body; it goes in a cookie.</summary>
public sealed record AuthResponse(string AccessToken, DateTimeOffset ExpiresAt, UserDto User);

/// <summary>Internal result of the auth service: the response plus the raw refresh token for the cookie.</summary>
public sealed record AuthResult(AuthResponse Response, string RefreshToken, DateTimeOffset RefreshTokenExpiresAt);
