using FilterHub.Domain.Entities;
using FilterHub.Domain.Enums;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace FilterHub.Infrastructure.Persistence;

/// <summary>
/// Idempotent development seed. Creates the demo Admin and Editor when they do not exist yet.
/// Passwords come from configuration (user-secrets), never from code. Catalogue data is added in Phase 2.
/// </summary>
public class DevelopmentSeeder(AppDbContext db, IPasswordHasher<User> hasher, TimeProvider clock, IConfiguration config, ILogger<DevelopmentSeeder> logger)
{
    public async Task SeedAsync(CancellationToken ct = default)
    {
        await EnsureUserAsync("Admin", UserRole.Admin, ct);
        await EnsureUserAsync("Editor", UserRole.Editor, ct);
        await db.SaveChangesAsync(ct);
    }

    private async Task EnsureUserAsync(string key, UserRole role, CancellationToken ct)
    {
        var email = config[$"Seed:{key}Email"]?.Trim().ToLowerInvariant();
        var password = config[$"Seed:{key}Password"];
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
        {
            logger.LogWarning("Seed:{Key}Email or Seed:{Key}Password is not configured; the demo {Role} is not seeded.", key, key, role);
            return;
        }

        if (await db.Users.AnyAsync(u => u.Email == email, ct))
        {
            return;
        }

        var user = new User { Name = $"Demo {key}", Email = email, Role = role, CreatedAt = clock.GetUtcNow() };
        user.PasswordHash = hasher.HashPassword(user, password);
        db.Users.Add(user);
        logger.LogInformation("Seeded demo {Role} {Email}.", role, email);
    }
}
