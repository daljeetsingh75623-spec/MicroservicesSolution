using InventoryService.DTOs;

namespace InventoryService.Services;

public interface IProductService
{
    Task<ProductResponse> CreateAsync(CreateProductRequest request);
    Task<PagedResult<ProductResponse>> GetAllAsync(int page, int pageSize);
    Task<ProductResponse> GetByIdAsync(Guid id);
    Task<ProductResponse> UpdateAsync(Guid id, UpdateProductRequest request);
    Task DeleteAsync(Guid id);
    Task<ProductResponse> ReduceStockAsync(Guid id, int quantity);
    Task<ProductResponse> RestoreStockAsync(Guid id, int quantity);
}

public class NotFoundAppException : Exception
{
    public NotFoundAppException(string message) : base(message) { }
}

public class ValidationAppException : Exception
{
    public ValidationAppException(string message) : base(message) { }
}

public class InsufficientStockException : Exception
{
    public InsufficientStockException(string message) : base(message) { }
}
