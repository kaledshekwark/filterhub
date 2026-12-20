using FilterHub.Domain.Entities;
using FilterHub.Domain.Enums;

namespace FilterHub.Application.Abstractions;

public interface IUserRepository
{
    Task<User?> GetByIdAsync(int id, CancellationToken ct);
    Task<User?> GetByEmailAsync(string normalizedEmail, CancellationToken ct);
    Task<bool> EmailExistsAsync(string normalizedEmail, CancellationToken ct);
    Task<int> CountByRoleAsync(UserRole role, CancellationToken ct);
    Task<IReadOnlyList<User>> ListAsync(CancellationToken ct);
    void Add(User user);
}
