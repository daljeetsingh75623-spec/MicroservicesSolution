using System.Security.Claims;
using OrderService.DTOs;
using OrderService.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace OrderService.Controllers;

[ApiController]
[Route("api/orders")]
[Authorize]
public class OrdersController : ControllerBase
{
    private readonly IOrderService _orderService;

    public OrdersController(IOrderService orderService)
    {
        _orderService = orderService;
    }

    [HttpPost]
    public async Task<ActionResult<OrderResponse>> Create([FromBody] CreateOrderRequest request)
    {
        var userId = CurrentUserId();
        var result = await _orderService.CreateOrderAsync(userId, request);
        return CreatedAtAction(nameof(GetById), new { id = result.OrderId }, result);
    }

    [HttpGet("my-orders")]
    public async Task<ActionResult<List<OrderResponse>>> MyOrders()
    {
        var userId = CurrentUserId();
        var result = await _orderService.GetMyOrdersAsync(userId);
        return Ok(result);
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<OrderResponse>> GetById(Guid id)
    {
        var result = await _orderService.GetByIdAsync(id, CurrentUserId(), IsAdmin());
        return Ok(result);
    }

    [HttpPatch("{id:guid}/cancel")]
    public async Task<ActionResult<OrderResponse>> Cancel(Guid id)
    {
        var result = await _orderService.CancelAsync(id, CurrentUserId(), IsAdmin());
        return Ok(result);
    }

    private Guid CurrentUserId() => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    private bool IsAdmin() => User.IsInRole("ADMIN");
}
