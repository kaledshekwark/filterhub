using FilterHub.Domain.Entities;

namespace FilterHub.Application.Abstractions;

public interface IRefreshTokenRepository
{
    /// <summary>Finds a token by its hash, with its user loaded.</summary>
    Task<RefreshToken?> GetByHashAsync(string tokenHash, CancellationToken ct);
    Task<IReadOnlyList<RefreshToken>> ListActiveForUserAsync(int userId, DateTimeOffset now, CancellationToken ct);
    void Add(RefreshToken token);
}
