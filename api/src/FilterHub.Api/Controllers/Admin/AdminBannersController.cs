using FilterHub.Api.Auth;
using FilterHub.Application.Catalogue;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FilterHub.Api.Controllers.Admin;

[ApiController]
[Route("api/admin/banners")]
[Authorize(Policy = Policies.AdminOrEditor)]
[Produces("application/json")]
public sealed class AdminBannersController(IBannerService banners) : ControllerBase
{
    /// <summary>All banners, including scheduled and expired ones.</summary>
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<BannerDto>>(StatusCodes.Status200OK)]
    public Task<IReadOnlyList<BannerDto>> List(CancellationToken ct) => banners.ListAsync(ct);

    [HttpPost]
    [ProducesResponseType<BannerDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<BannerDto>> Create(BannerRequest request, CancellationToken ct) =>
        StatusCode(StatusCodes.Status201Created, await banners.CreateAsync(request, ct));

    [HttpPut("{id:int}")]
    [ProducesResponseType<BannerDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<BannerDto> Update(int id, BannerRequest request, CancellationToken ct) => banners.UpdateAsync(id, request, ct);

    [HttpDelete("{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        await banners.DeleteAsync(id, ct);
        return NoContent();
    }
}
