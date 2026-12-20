using FilterHub.Api.Auth;
using FilterHub.Application.Common;
using FilterHub.Application.Orders;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FilterHub.Api.Controllers.Admin;

[ApiController]
[Route("api/admin/orders")]
[Authorize(Policy = Policies.AdminOrEditor)]
[Produces("application/json")]
public sealed class AdminOrdersController(IOrderService orders) : ControllerBase
{
    /// <summary>Orders with their items, newest first.</summary>
    [HttpGet]
    [ProducesResponseType<PagedResult<OrderDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public Task<PagedResult<OrderDto>> List([FromQuery] OrderListQuery query, CancellationToken ct) => orders.SearchAsync(query, ct);

    /// <summary>New can become Confirmed, Confirmed can become Delivered, and both can be Cancelled, which returns the stock.</summary>
    [HttpPatch("{id:int}/status")]
    [ProducesResponseType<OrderDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public Task<OrderDto> ChangeStatus(int id, UpdateOrderStatusRequest request, CancellationToken ct) =>
        orders.ChangeStatusAsync(id, request.Status!.Value, ct);
}
