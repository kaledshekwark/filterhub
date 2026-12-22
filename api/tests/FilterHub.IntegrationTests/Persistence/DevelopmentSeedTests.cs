using FilterHub.Domain.Entities;
using FilterHub.Infrastructure.Persistence;
using FilterHub.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace FilterHub.IntegrationTests.Persistence;

public class DevelopmentSeedTests(ApiFactory factory) : IntegrationTest(factory)
{
    [Fact]
    public async Task Seeding_twice_creates_everything_once()
    {
        await using var app = Factory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("Seed:AdminEmail", "admin@filterhub.test");
            builder.UseSetting("Seed:AdminPassword", "Seed-Admin-1");
            builder.UseSetting("Seed:EditorEmail", "editor@filterhub.test");
            builder.UseSetting("Seed:EditorPassword", "Seed-Editor-1");
            builder.UseSetting("Seed:WhatsAppNumber", "12025550123");
            builder.UseSetting("Seed:ProductCount", "60");
        });

        for (var run = 0; run < 2; run++)
        {
            using var scope = app.Services.CreateScope();
            await scope.ServiceProvider.GetRequiredService<DevelopmentSeeder>().SeedAsync(Ct);
        }

        using var check = app.Services.CreateScope();
        var db = check.ServiceProvider.GetRequiredService<AppDbContext>();
        (await db.Users.CountAsync(Ct)).ShouldBe(2);
        (await db.Categories.CountAsync(Ct)).ShouldBe(5);
        (await db.Products.CountAsync(Ct)).ShouldBe(60);
        (await db.Products.CountAsync(p => p.Images.Any(), Ct)).ShouldBe(60);
        (await db.Settings.SingleAsync(Ct)).ShouldSatisfyAllConditions(
            s => s.Key.ShouldBe(Setting.WhatsAppNumber), s => s.Value.ShouldBe("12025550123"));
    }
}
