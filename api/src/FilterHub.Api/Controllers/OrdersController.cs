using FilterHub.Api.RateLimiting;
using FilterHub.Application.Orders;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace FilterHub.Api.Controllers;

[ApiController]
[Route("api/orders")]
[AllowAnonymous]
[Produces("application/json")]
public sealed class OrdersController(IOrderService orders) : ControllerBase
{
    /// <summary>
    /// Places an order. The server sets the prices, takes the stock and returns a WhatsApp link with the order written out.
    /// A 409 lists the lines that cannot be ordered in "lines": productId, reason and available quantity.
    /// </summary>
    [HttpPost]
    [EnableRateLimiting(RateLimitingSetup.OrdersPolicy)]
    [ProducesResponseType<OrderCreatedDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<OrderCreatedDto>> Create(CreateOrderRequest request, CancellationToken ct) =>
        StatusCode(StatusCodes.Status201Created, await orders.CreateAsync(request, ct));
}
