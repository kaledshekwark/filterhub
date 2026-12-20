using FilterHub.Application.Common;
using FilterHub.Application.Media;
using FilterHub.Application.Users;
using FilterHub.Domain.Entities;
using FilterHub.Domain.Enums;
using FilterHub.Infrastructure.Persistence.Seed;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace FilterHub.Infrastructure.Persistence;

/// <summary>
/// Idempotent development seed: demo Admin and Editor, the WhatsApp number, five categories and the demo products.
/// Passwords come from configuration (user-secrets), never from code.
/// </summary>
public class DevelopmentSeeder(AppDbContext db, IPasswordHasher<User> hasher, TimeProvider clock, IConfiguration config, IUserService users, IMediaStorage media, ILogger<DevelopmentSeeder> logger)
{
    public async Task SeedAsync(CancellationToken ct = default)
    {
        await SeedUsersAsync(ct);
        await EnsureSettingAsync(Setting.WhatsAppNumber, ct);
        await EnsureCatalogueAsync(ct);
    }

    private async Task SeedUsersAsync(CancellationToken ct)
    {
        await EnsureUserAsync("Admin", UserRole.Admin, ct);
        await EnsureUserAsync("Editor", UserRole.Editor, ct);
        await db.SaveChangesAsync(ct);
    }

    /// <summary>
    /// Sets the demo accounts' passwords to the current Seed:AdminPassword and Seed:EditorPassword, because
    /// <see cref="SeedAsync"/> never touches existing users. Goes through <see cref="IUserService"/>, so the
    /// password is hashed as usual, the lockout is cleared and old sessions are revoked.
    /// </summary>
    public async Task ResetPasswordsAsync(CancellationToken ct = default)
    {
        // Check both before changing either, so a bad value never leaves the reset half done.
        var admin = ReadResetRequest("Admin");
        var editor = ReadResetRequest("Editor");

        await SeedUsersAsync(ct); // creates the accounts if they are missing
        await ResetAsync(admin, ct);
        await ResetAsync(editor, ct);
    }

    private (string Email, UpdateUserRequest Request) ReadResetRequest(string key)
    {
        var email = config[$"Seed:{key}Email"];
        var password = config[$"Seed:{key}Password"];
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
        {
            throw new InvalidOperationException($"Set Seed:{key}Email and Seed:{key}Password first.");
        }

        var request = new UpdateUserRequest(Name: null, Role: null, Password: password, Unlock: true);
        var result = new UpdateUserRequestValidator().Validate(request);
        if (!result.IsValid)
        {
            throw new InvalidOperationException(
                $"Seed:{key}Password is not valid: {string.Join(" ", result.Errors.Select(e => e.ErrorMessage))}");
        }

        return (EmailNormalizer.Normalize(email), request);
    }

    private async Task ResetAsync((string Email, UpdateUserRequest Request) reset, CancellationToken ct)
    {
        var id = await db.Users.Where(u => u.Email == reset.Email).Select(u => u.Id).SingleAsync(ct);
        await users.UpdateAsync(id, reset.Request, ct);
        logger.LogInformation("Reset the password of {Email}.", reset.Email);
    }

    private async Task EnsureSettingAsync(string key, CancellationToken ct)
    {
        var value = config[$"Seed:{key}"];
        if (!string.IsNullOrWhiteSpace(value) && !await db.Settings.AnyAsync(s => s.Key == key, ct))
        {
            db.Settings.Add(new Setting { Key = key, Value = value });
            await db.SaveChangesAsync(ct);
        }
    }

    /// <summary>
    /// Runs only while there are no products, so demo products that were deleted on purpose do not come back.
    /// One SaveChanges is one transaction: the catalogue is created completely or not at all.
    /// </summary>
    private async Task EnsureCatalogueAsync(CancellationToken ct)
    {
        if (await db.Products.AnyAsync(ct))
        {
            return;
        }

        var existing = await db.Categories.ToDictionaryAsync(c => c.Slug, ct);
        var categories = DemoCatalogue.Categories().Select(c => existing.GetValueOrDefault(c.Slug, c)).ToList();
        var images = await DemoImages.SaveAsync(media, ct);
        var products = DemoCatalogue.Products(config.GetValue("Seed:ProductCount", 5000), categories, images, clock.GetUtcNow()).ToList();

        db.Products.AddRange(products); // new categories are inserted through the navigation property
        await db.SaveChangesAsync(ct);
        db.ChangeTracker.Clear();
        logger.LogInformation("Seeded {Products} demo products.", products.Count);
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
