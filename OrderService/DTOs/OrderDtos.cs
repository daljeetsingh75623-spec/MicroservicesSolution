using System.ComponentModel.DataAnnotations;

namespace OrderService.DTOs;

public class OrderItemRequest
{
    [Required]
    public Guid ProductId { get; set; }

    [Range(1, int.MaxValue)]
    public int Quantity { get; set; }
}

public class CreateOrderRequest
{
    [Required, MinLength(1, ErrorMessage = "At least one order item is required.")]
    public List<OrderItemRequest> Items { get; set; } = new();
}

public class OrderItemResponse
{
    public Guid OrderItemId { get; set; }
    public Guid ProductId { get; set; }
    public int Quantity { get; set; }
}

public class OrderResponse
{
    public Guid OrderId { get; set; }
    public Guid UserId { get; set; }
    public string OrderStatus { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public List<OrderItemResponse> Items { get; set; } = new();
}

public class ErrorResponse
{
    public string Message { get; set; } = string.Empty;
    public string? Detail { get; set; }
}

// --- Inventory service client contracts ---

public class InventoryProductDto
{
    public Guid ProductId { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public int StockQty { get; set; }
    public bool IsActive { get; set; }
}

public class StockAdjustmentRequest
{
    public int Quantity { get; set; }
}
