using System.ComponentModel.DataAnnotations;

namespace InventoryService.DTOs;

public class CreateProductRequest
{
    [Required, MaxLength(150)]
    public string ProductName { get; set; } = string.Empty;

    [Range(0, int.MaxValue)]
    public int StockQty { get; set; }

    public bool IsActive { get; set; } = true;
}

public class UpdateProductRequest
{
    [Required, MaxLength(150)]
    public string ProductName { get; set; } = string.Empty;

    [Range(0, int.MaxValue)]
    public int StockQty { get; set; }

    public bool IsActive { get; set; } = true;
}

public class ReduceStockRequest
{
    [Range(1, int.MaxValue)]
    public int Quantity { get; set; }
}

public class RestoreStockRequest
{
    [Range(1, int.MaxValue)]
    public int Quantity { get; set; }
}

public class ProductResponse
{
    public Guid ProductId { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public int StockQty { get; set; }
    public bool IsActive { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
}

public class PagedResult<T>
{
    public List<T> Items { get; set; } = new();
    public int Page { get; set; }
    public int PageSize { get; set; }
    public int TotalCount { get; set; }
    public int TotalPages => PageSize == 0 ? 0 : (int)Math.Ceiling(TotalCount / (double)PageSize);
}

public class ErrorResponse
{
    public string Message { get; set; } = string.Empty;
    public string? Detail { get; set; }
}
