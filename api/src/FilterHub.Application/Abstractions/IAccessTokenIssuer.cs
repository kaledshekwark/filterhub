using FilterHub.Domain.Entities;

namespace FilterHub.Application.Abstractions;

public sealed record AccessToken(string Value, DateTimeOffset ExpiresAt);

/// <summary>Creates signed access tokens (JWT). Implemented in the API layer, which owns the signing key.</summary>
public interface IAccessTokenIssuer
{
    AccessToken Issue(User user);
}
