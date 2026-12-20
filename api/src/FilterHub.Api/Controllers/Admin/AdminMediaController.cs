using FilterHub.Api.Auth;
using FilterHub.Application.Common;
using FilterHub.Application.Media;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FilterHub.Api.Controllers.Admin;

[ApiController]
[Route("api/admin/media")]
[Authorize(Policy = Policies.AdminOrEditor)]
[Produces("application/json")]
public sealed class AdminMediaController(IMediaStorage media) : ControllerBase
{
    private const int MaxFileBytes = 10 * 1024 * 1024;

    /// <summary>
    /// Uploads a JPEG, PNG or WebP image (10 MB at most), resizes it to at most 1200 px wide and stores it as WebP.
    /// Send the result in a product's images or as a banner's imageUrl.
    /// </summary>
    [HttpPost]
    [RequestSizeLimit(MaxFileBytes + (64 * 1024))] // the extra covers the multipart envelope
    [ProducesResponseType<StoredImage>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<StoredImage>> Upload(IFormFile file, CancellationToken ct)
    {
        if (file.Length is 0 or > MaxFileBytes)
        {
            throw new InvalidInputException("The file must not be empty or larger than 10 MB.");
        }

        await using var content = file.OpenReadStream();
        var image = await media.SaveImageAsync(content, ct);
        return Created(image.Url, image);
    }
}
