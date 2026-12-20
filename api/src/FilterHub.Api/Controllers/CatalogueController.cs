using FilterHub.Application.Catalogue;
using FilterHub.Application.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FilterHub.Api.Controllers;

/// <summary>Everything a visitor can read without signing in.</summary>
[ApiController]
[Route("api")]
[AllowAnonymous]
[Produces("application/json")]
public sealed class CatalogueController(IProductService products, ICategoryService categories, IBannerService banners) : ControllerBase
{
    /// <summary>Active products with search, filters, sorting and paging.</summary>
    [HttpGet("products")]
    [ProducesResponseType<PagedResult<ProductListItemDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public Task<PagedResult<ProductListItemDto>> Products([FromQuery] ProductListQuery query, CancellationToken ct) => products.SearchAsync(query, ct);

    [HttpGet("products/{slug}")]
    [ProducesResponseType<ProductDetailsDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<ProductDetailsDto> Product(string slug, CancellationToken ct) => products.GetBySlugAsync(slug, ct);

    [HttpGet("categories")]
    [ProducesResponseType<IReadOnlyList<CategoryDto>>(StatusCodes.Status200OK)]
    public Task<IReadOnlyList<CategoryDto>> Categories(CancellationToken ct) => categories.ListAsync(ct);

    /// <summary>Banners whose date range includes the current moment.</summary>
    [HttpGet("banners/active")]
    [ProducesResponseType<IReadOnlyList<BannerDto>>(StatusCodes.Status200OK)]
    public Task<IReadOnlyList<BannerDto>> ActiveBanners(CancellationToken ct) => banners.ListActiveAsync(ct);
}
