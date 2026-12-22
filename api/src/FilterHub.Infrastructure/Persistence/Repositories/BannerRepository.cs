using FilterHub.Application.Catalogue;
using FilterHub.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace FilterHub.Infrastructure.Persistence.Repositories;

public class BannerRepository(AppDbContext db) : IBannerRepository
{
    public Task<IReadOnlyList<BannerDto>> ListActiveAsync(DateTimeOffset now, CancellationToken ct) =>
        ProjectAsync(db.Banners.Where(b => b.StartsAt <= now && b.EndsAt > now), ct);

    public Task<IReadOnlyList<BannerDto>> ListAsync(CancellationToken ct) => ProjectAsync(db.Banners, ct);

    public Task<Banner?> GetByIdAsync(int id, CancellationToken ct) => db.Banners.FirstOrDefaultAsync(b => b.Id == id, ct);

    public void Add(Banner banner) => db.Banners.Add(banner);

    public void Remove(Banner banner) => db.Banners.Remove(banner);

    private static async Task<IReadOnlyList<BannerDto>> ProjectAsync(IQueryable<Banner> banners, CancellationToken ct) =>
        await banners.AsNoTracking()
            .OrderByDescending(b => b.StartsAt).ThenByDescending(b => b.Id)
            .Select(b => new BannerDto(b.Id, b.TitleAr, b.TitleEn, b.ImageUrl, b.Link, b.StartsAt, b.EndsAt))
            .ToListAsync(ct);
}
