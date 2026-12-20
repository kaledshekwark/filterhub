using FilterHub.Application.Abstractions;
using FilterHub.Application.Common;
using FilterHub.Domain.Entities;

namespace FilterHub.Application.Catalogue;

public sealed class BannerService(IBannerRepository banners, IUnitOfWork unitOfWork, TimeProvider clock) : IBannerService
{
    public Task<IReadOnlyList<BannerDto>> ListActiveAsync(CancellationToken ct) => banners.ListActiveAsync(clock.GetUtcNow(), ct);

    public Task<IReadOnlyList<BannerDto>> ListAsync(CancellationToken ct) => banners.ListAsync(ct);

    public async Task<BannerDto> CreateAsync(BannerRequest request, CancellationToken ct)
    {
        var banner = new Banner();
        Apply(banner, request);
        banners.Add(banner);
        await unitOfWork.SaveChangesAsync(ct);
        return BannerDto.From(banner);
    }

    public async Task<BannerDto> UpdateAsync(int id, BannerRequest request, CancellationToken ct)
    {
        var banner = await FindAsync(id, ct);
        Apply(banner, request);
        await unitOfWork.SaveChangesAsync(ct);
        return BannerDto.From(banner);
    }

    public async Task DeleteAsync(int id, CancellationToken ct)
    {
        banners.Remove(await FindAsync(id, ct));
        await unitOfWork.SaveChangesAsync(ct);
    }

    private async Task<Banner> FindAsync(int id, CancellationToken ct) =>
        await banners.GetByIdAsync(id, ct) ?? throw new NotFoundException($"Banner {id} was not found.");

    private static void Apply(Banner banner, BannerRequest request)
    {
        banner.TitleAr = request.TitleAr.Trim();
        banner.TitleEn = request.TitleEn.Trim();
        banner.ImageUrl = request.ImageUrl;
        banner.Link = request.Link;
        banner.StartsAt = request.StartsAt;
        banner.EndsAt = request.EndsAt;
    }
}
