using System.Net;
using System.Net.Http.Json;
using OrderService.DTOs;

namespace OrderService.Services;

/// <summary>
/// Talks to Inventory Service. Every call is authenticated with the shared internal
/// API key so Order Service can orchestrate stock changes without impersonating a user.
/// </summary>
public class InventoryClient : IInventoryClient
{
    private readonly HttpClient _http;
    private readonly ILogger<InventoryClient> _logger;

    public InventoryClient(HttpClient http, IConfiguration config, ILogger<InventoryClient> logger)
    {
        _http = http;
        _logger = logger;
        _http.DefaultRequestHeaders.Remove("X-Internal-Api-Key");
        _http.DefaultRequestHeaders.Add("X-Internal-Api-Key", config["Internal:ApiKey"]);
    }

    public async Task<InventoryProductDto?> GetProductAsync(Guid productId, CancellationToken ct = default)
    {
        var response = await _http.GetAsync($"/api/products/{productId}", ct);

        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<InventoryProductDto>(cancellationToken: ct);
    }

    public async Task<bool> ReduceStockAsync(Guid productId, int quantity, CancellationToken ct = default)
    {
        var response = await _http.PostAsJsonAsync(
            $"/api/products/{productId}/reduce_stock",
            new StockAdjustmentRequest { Quantity = quantity },
            ct);

        if (response.IsSuccessStatusCode)
        {
            return true;
        }

        _logger.LogWarning(
            "Failed to reduce stock for product {ProductId} by {Quantity}. Status: {StatusCode}",
            productId, quantity, response.StatusCode);
        return false;
    }

    public async Task RestoreStockAsync(Guid productId, int quantity, CancellationToken ct = default)
    {
        try
        {
            var response = await _http.PostAsJsonAsync(
                $"/api/products/{productId}/restore_stock",
                new StockAdjustmentRequest { Quantity = quantity },
                ct);

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogError(
                    "COMPENSATION FAILED: could not restore {Quantity} units for product {ProductId}. Manual reconciliation required.",
                    quantity, productId);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex,
                "COMPENSATION FAILED: exception restoring {Quantity} units for product {ProductId}. Manual reconciliation required.",
                quantity, productId);
        }
    }
}
