using InventoryService.DTOs;
using InventoryService.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace InventoryService.Controllers;

[ApiController]
[Route("api/products")]
public class ProductsController : ControllerBase
{
    private readonly IProductService _productService;

    public ProductsController(IProductService productService)
    {
        _productService = productService;
    }

    [HttpPost]
    [Authorize(Roles = "ADMIN")]
    public async Task<ActionResult<ProductResponse>> Create([FromBody] CreateProductRequest request)
    {
        var result = await _productService.CreateAsync(request);
        return CreatedAtAction(nameof(GetById), new { id = result.ProductId }, result);
    }

    [HttpGet]
    [Authorize]
    public async Task<ActionResult<PagedResult<ProductResponse>>> GetAll([FromQuery] int page = 1, [FromQuery] int pageSize = 20)
    {
        var result = await _productService.GetAllAsync(page, pageSize);
        return Ok(result);
    }

    [HttpGet("{id:guid}")]
    [Authorize]
    public async Task<ActionResult<ProductResponse>> GetById(Guid id)
    {
        var result = await _productService.GetByIdAsync(id);
        return Ok(result);
    }

    [HttpPut("{id:guid}")]
    [Authorize(Roles = "ADMIN")]
    public async Task<ActionResult<ProductResponse>> Update(Guid id, [FromBody] UpdateProductRequest request)
    {
        var result = await _productService.UpdateAsync(id, request);
        return Ok(result);
    }

    [HttpDelete("{id:guid}")]
    [Authorize(Roles = "ADMIN")]
    public async Task<IActionResult> Delete(Guid id)
    {
        await _productService.DeleteAsync(id);
        return NoContent();
    }

    // Called either by an Admin directly, or by Order Service (via internal API key)
    // as part of the order placement transaction.
    [HttpPost("{id:guid}/reduce_stock")]
    [Authorize(Policy = AppPolicies.AdminOrInternal)]
    public async Task<ActionResult<ProductResponse>> ReduceStock(Guid id, [FromBody] ReduceStockRequest request)
    {
        var result = await _productService.ReduceStockAsync(id, request.Quantity);
        return Ok(result);
    }

    // Called by Order Service when an order is cancelled or a saga step fails and stock
    // needs to be compensated back.
    [HttpPost("{id:guid}/restore_stock")]
    [Authorize(Policy = AppPolicies.AdminOrInternal)]
    public async Task<ActionResult<ProductResponse>> RestoreStock(Guid id, [FromBody] RestoreStockRequest request)
    {
        var result = await _productService.RestoreStockAsync(id, request.Quantity);
        return Ok(result);
    }
}
