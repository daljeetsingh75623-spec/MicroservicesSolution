using OrderService.DTOs;

namespace OrderService.Services;

public interface IInventoryClient
{
    Task<InventoryProductDto?> GetProductAsync(Guid productId, CancellationToken ct = default);
    Task<bool> ReduceStockAsync(Guid productId, int quantity, CancellationToken ct = default);
    Task RestoreStockAsync(Guid productId, int quantity, CancellationToken ct = default);
}
