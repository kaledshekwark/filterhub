using FilterHub.Api.Auth;
using FilterHub.Application.Settings;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FilterHub.Api.Controllers.Admin;

[ApiController]
[Route("api/admin/settings")]
[Authorize(Policy = Policies.AdminOnly)]
[Produces("application/json")]
public sealed class AdminSettingsController(ISettingsService settings) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType<SettingsDto>(StatusCodes.Status200OK)]
    public Task<SettingsDto> Get(CancellationToken ct) => settings.GetAsync(ct);

    [HttpPut]
    [ProducesResponseType<SettingsDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public Task<SettingsDto> Update(UpdateSettingsRequest request, CancellationToken ct) => settings.UpdateAsync(request, ct);
}
