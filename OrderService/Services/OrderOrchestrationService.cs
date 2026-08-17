using OrderService.Data;
using OrderService.DTOs;
using OrderService.Models;
using Microsoft.EntityFrameworkCore;

namespace OrderService.Services;

/// <summary>
/// Orders span two databases (order_db and inventory_db owned by different services), so a
/// classic DB transaction can't cover both. This implements an orchestration-style saga:
/// validate everything first, then reduce stock item-by-item, and if any step fails,
/// compensate (restore) everything already reduced before rejecting the whole order.
/// The order row itself is only ever persisted once every stock reduction has succeeded,
/// so a half-finished order is never visible to the user.
/// </summary>
public class OrderOrchestrationService : IOrderService
{
    private readonly OrderDbContext _db;
    private readonly IInventoryClient _inventoryClient;
    private readonly ILogger<OrderOrchestrationService> _logger;

    public OrderOrchestrationService(OrderDbContext db, IInventoryClient inventoryClient, ILogger<OrderOrchestrationService> logger)
    {
        _db = db;
        _inventoryClient = inventoryClient;
        _logger = logger;
    }

    public async Task<OrderResponse> CreateOrderAsync(Guid userId, CreateOrderRequest request)
    {
        if (request.Items is null || request.Items.Count == 0)
        {
            throw new ValidationAppException("An order must contain at least one item.");
        }

        // Merge duplicate product entries so we don't double-validate/reduce the same product.
        var mergedItems = request.Items
            .GroupBy(i => i.ProductId)
            .Select(g => new OrderItemRequest { ProductId = g.Key, Quantity = g.Sum(x => x.Quantity) })
            .ToList();

        // Step 1: validate every product exists, is active, and has enough stock.
        foreach (var item in mergedItems)
        {
            var product = await _inventoryClient.GetProductAsync(item.ProductId)
                ?? throw new ValidationAppException($"Product '{item.ProductId}' does not exist.");

            if (!product.IsActive)
            {
                throw new ValidationAppException($"Product '{item.ProductId}' is not active.");
            }

            if (product.StockQty < item.Quantity)
            {
                throw new ValidationAppException(
                    $"Insufficient stock for product '{item.ProductId}'. Available: {product.StockQty}, requested: {item.Quantity}.");
            }
        }

        // Step 2: reduce stock item-by-item, compensating everything already reduced if one fails.
        var reduced = new List<OrderItemRequest>();
        foreach (var item in mergedItems)
        {
            var success = await _inventoryClient.ReduceStockAsync(item.ProductId, item.Quantity);
            if (!success)
            {
                _logger.LogWarning("Stock reduction failed for product {ProductId}; compensating {Count} prior reductions.",
                    item.ProductId, reduced.Count);

                foreach (var done in reduced)
                {
                    await _inventoryClient.RestoreStockAsync(done.ProductId, done.Quantity);
                }

                throw new ValidationAppException(
                    $"Could not reserve stock for product '{item.ProductId}'. The order was not placed.");
            }

            reduced.Add(item);
        }

        // Step 3: persist the order now that stock has been reserved for every item.
        var order = new Order
        {
            UserId = userId,
            OrderStatus = Models.OrderStatus.Confirmed,
            CreatedAt = DateTime.UtcNow,
            Items = mergedItems.Select(i => new OrderItem
            {
                ProductId = i.ProductId,
                Quantity = i.Quantity
            }).ToList()
        };

        try
        {
            _db.Orders.Add(order);
            await _db.SaveChangesAsync();
        }
        catch (Exception ex)
        {
            // Persisting the order failed after stock was already reserved - compensate.
            _logger.LogError(ex, "Failed to persist order after reserving stock. Compensating all reductions.");
            foreach (var done in reduced)
            {
                await _inventoryClient.RestoreStockAsync(done.ProductId, done.Quantity);
            }
            throw;
        }

        _logger.LogInformation("Order {OrderId} created for user {UserId} with {ItemCount} item(s).",
            order.OrderId, userId, order.Items.Count);

        return ToResponse(order);
    }

    public async Task<List<OrderResponse>> GetMyOrdersAsync(Guid userId)
    {
        var orders = await _db.Orders
            .Include(o => o.Items)
            .AsNoTracking()
            .Where(o => o.UserId == userId)
            .OrderByDescending(o => o.CreatedAt)
            .ToListAsync();

        return orders.Select(ToResponse).ToList();
    }

    public async Task<OrderResponse> GetByIdAsync(Guid orderId, Guid requestingUserId, bool isAdmin)
    {
        var order = await _db.Orders
            .Include(o => o.Items)
            .AsNoTracking()
            .FirstOrDefaultAsync(o => o.OrderId == orderId)
            ?? throw new NotFoundAppException($"Order '{orderId}' was not found.");

        if (!isAdmin && order.UserId != requestingUserId)
        {
            throw new ForbiddenAppException("You do not have access to this order.");
        }

        return ToResponse(order);
    }

    public async Task<OrderResponse> CancelAsync(Guid orderId, Guid requestingUserId, bool isAdmin)
    {
        var order = await _db.Orders
            .Include(o => o.Items)
            .FirstOrDefaultAsync(o => o.OrderId == orderId)
            ?? throw new NotFoundAppException($"Order '{orderId}' was not found.");

        if (!isAdmin && order.UserId != requestingUserId)
        {
            throw new ForbiddenAppException("You do not have access to this order.");
        }

        if (order.OrderStatus == Models.OrderStatus.Cancelled)
        {
            throw new ValidationAppException("This order is already cancelled.");
        }

        // Restore stock for every item before flipping the status.
        foreach (var item in order.Items)
        {
            await _inventoryClient.RestoreStockAsync(item.ProductId, item.Quantity);
        }

        order.OrderStatus = Models.OrderStatus.Cancelled;
        await _db.SaveChangesAsync();

        _logger.LogInformation("Order {OrderId} cancelled by user {UserId}.", orderId, requestingUserId);
        return ToResponse(order);
    }

    private static OrderResponse ToResponse(Order order) => new()
    {
        OrderId = order.OrderId,
        UserId = order.UserId,
        OrderStatus = order.OrderStatus,
        CreatedAt = order.CreatedAt,
        Items = order.Items.Select(i => new OrderItemResponse
        {
            OrderItemId = i.OrderItemId,
            ProductId = i.ProductId,
            Quantity = i.Quantity
        }).ToList()
    };
}
