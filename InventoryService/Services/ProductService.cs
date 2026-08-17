using InventoryService.Data;
using InventoryService.DTOs;
using InventoryService.Models;
using Microsoft.EntityFrameworkCore;

namespace InventoryService.Services;

public class ProductService : IProductService
{
    private readonly InventoryDbContext _db;
    private readonly ILogger<ProductService> _logger;

    public ProductService(InventoryDbContext db, ILogger<ProductService> logger)
    {
        _db = db;
        _logger = logger;
    }

    public async Task<ProductResponse> CreateAsync(CreateProductRequest request)
    {
        var product = new Product
        {
            ProductName = request.ProductName.Trim(),
            StockQty = request.StockQty,
            IsActive = request.IsActive,
            CreatedAt = DateTime.UtcNow
        };

        _db.Products.Add(product);
        await _db.SaveChangesAsync();

        _logger.LogInformation("Product created: {ProductId} - {ProductName}", product.ProductId, product.ProductName);
        return ToResponse(product);
    }

    public async Task<PagedResult<ProductResponse>> GetAllAsync(int page, int pageSize)
    {
        page = page < 1 ? 1 : page;
        pageSize = pageSize is < 1 or > 100 ? 20 : pageSize;

        var query = _db.Products.AsNoTracking().OrderBy(p => p.CreatedAt);

        var totalCount = await query.CountAsync();
        var items = await query
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(p => ToResponse(p))
            .ToListAsync();

        return new PagedResult<ProductResponse>
        {
            Items = items,
            Page = page,
            PageSize = pageSize,
            TotalCount = totalCount
        };
    }

    public async Task<ProductResponse> GetByIdAsync(Guid id)
    {
        var product = await _db.Products.FindAsync(id)
            ?? throw new NotFoundAppException($"Product '{id}' was not found.");
        return ToResponse(product);
    }

    public async Task<ProductResponse> UpdateAsync(Guid id, UpdateProductRequest request)
    {
        var product = await _db.Products.FindAsync(id)
            ?? throw new NotFoundAppException($"Product '{id}' was not found.");

        product.ProductName = request.ProductName.Trim();
        product.StockQty = request.StockQty;
        product.IsActive = request.IsActive;
        product.UpdatedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync();
        _logger.LogInformation("Product updated: {ProductId}", product.ProductId);
        return ToResponse(product);
    }

    public async Task DeleteAsync(Guid id)
    {
        var product = await _db.Products.FindAsync(id)
            ?? throw new NotFoundAppException($"Product '{id}' was not found.");

        _db.Products.Remove(product);
        await _db.SaveChangesAsync();
        _logger.LogInformation("Product deleted: {ProductId}", id);
    }

    public async Task<ProductResponse> ReduceStockAsync(Guid id, int quantity)
    {
        if (quantity <= 0)
        {
            throw new ValidationAppException("Quantity to reduce must be greater than zero.");
        }

        var product = await _db.Products.FindAsync(id)
            ?? throw new NotFoundAppException($"Product '{id}' was not found.");

        if (!product.IsActive)
        {
            throw new ValidationAppException($"Product '{id}' is not active.");
        }

        if (product.StockQty < quantity)
        {
            throw new InsufficientStockException(
                $"Insufficient stock for product '{id}'. Available: {product.StockQty}, requested: {quantity}.");
        }

        product.StockQty -= quantity;
        product.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();

        _logger.LogInformation("Reduced stock for product {ProductId} by {Quantity}. New stock: {StockQty}", id, quantity, product.StockQty);
        return ToResponse(product);
    }

    public async Task<ProductResponse> RestoreStockAsync(Guid id, int quantity)
    {
        if (quantity <= 0)
        {
            throw new ValidationAppException("Quantity to restore must be greater than zero.");
        }

        var product = await _db.Products.FindAsync(id)
            ?? throw new NotFoundAppException($"Product '{id}' was not found.");

        product.StockQty += quantity;
        product.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();

        _logger.LogInformation("Restored stock for product {ProductId} by {Quantity}. New stock: {StockQty}", id, quantity, product.StockQty);
        return ToResponse(product);
    }

    private static ProductResponse ToResponse(Product product) => new()
    {
        ProductId = product.ProductId,
        ProductName = product.ProductName,
        StockQty = product.StockQty,
        IsActive = product.IsActive,
        CreatedAt = product.CreatedAt,
        UpdatedAt = product.UpdatedAt
    };
}
