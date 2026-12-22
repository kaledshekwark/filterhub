using FilterHub.Application.Abstractions;
using FilterHub.Domain.Entities;
using FilterHub.Domain.Enums;

namespace FilterHub.UnitTests.Fakes;

/// <summary>In-memory stand-ins for the repositories, so services are tested without a database.</summary>
public sealed class InMemoryStore : IUserRepository, IRefreshTokenRepository, IUnitOfWork
{
    public List<User> Users { get; } = [];
    public List<RefreshToken> Tokens { get; } = [];
    public int SaveCount { get; private set; }

    Task<User?> IUserRepository.GetByIdAsync(int id, CancellationToken ct) =>
        Task.FromResult(Users.FirstOrDefault(u => u.Id == id));

    Task<User?> IUserRepository.GetByEmailAsync(string normalizedEmail, CancellationToken ct) =>
        Task.FromResult(Users.FirstOrDefault(u => u.Email == normalizedEmail));

    Task<bool> IUserRepository.EmailExistsAsync(string normalizedEmail, CancellationToken ct) =>
        Task.FromResult(Users.Any(u => u.Email == normalizedEmail));

    Task<int> IUserRepository.CountByRoleAsync(UserRole role, CancellationToken ct) =>
        Task.FromResult(Users.Count(u => u.Role == role));

    Task<IReadOnlyList<User>> IUserRepository.ListAsync(CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<User>>([.. Users]);

    void IUserRepository.Add(User user)
    {
        user.Id = Users.Count + 1;
        Users.Add(user);
    }

    Task<RefreshToken?> IRefreshTokenRepository.GetByHashAsync(string tokenHash, CancellationToken ct) =>
        Task.FromResult(Tokens.FirstOrDefault(t => t.TokenHash == tokenHash));

    Task<IReadOnlyList<RefreshToken>> IRefreshTokenRepository.ListActiveForUserAsync(int userId, DateTimeOffset now, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<RefreshToken>>([.. Tokens.Where(t => t.UserId == userId && t.IsActive(now))]);

    void IRefreshTokenRepository.Add(RefreshToken token)
    {
        token.Id = Tokens.Count + 1;
        Tokens.Add(token);
    }

    Task<T> IUnitOfWork.InTransactionAsync<T>(Func<CancellationToken, Task<T>> work, CancellationToken ct) => work(ct);

    Task IUnitOfWork.SaveChangesAsync(CancellationToken ct)
    {
        SaveCount++;
        return Task.CompletedTask;
    }
}
