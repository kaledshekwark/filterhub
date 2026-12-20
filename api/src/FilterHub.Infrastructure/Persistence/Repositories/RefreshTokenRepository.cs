using FilterHub.Application.Abstractions;
using FilterHub.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace FilterHub.Infrastructure.Persistence.Repositories;

public class RefreshTokenRepository(AppDbContext db) : IRefreshTokenRepository
{
    public Task<RefreshToken?> GetByHashAsync(string tokenHash, CancellationToken ct) =>
        db.RefreshTokens.Include(t => t.User).FirstOrDefaultAsync(t => t.TokenHash == tokenHash, ct);

    public async Task<IReadOnlyList<RefreshToken>> ListActiveForUserAsync(int userId, DateTimeOffset now, CancellationToken ct) =>
        await db.RefreshTokens.Where(t => t.UserId == userId && t.RevokedAt == null && t.ExpiresAt > now).ToListAsync(ct);

    public void Add(RefreshToken token) => db.RefreshTokens.Add(token);
}
