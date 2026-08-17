using OrderService.DTOs;

namespace OrderService.Services;

public interface IOrderService
{
    Task<OrderResponse> CreateOrderAsync(Guid userId, CreateOrderRequest request);
    Task<List<OrderResponse>> GetMyOrdersAsync(Guid userId);
    Task<OrderResponse> GetByIdAsync(Guid orderId, Guid requestingUserId, bool isAdmin);
    Task<OrderResponse> CancelAsync(Guid orderId, Guid requestingUserId, bool isAdmin);
}

public class NotFoundAppException : Exception
{
    public NotFoundAppException(string message) : base(message) { }
}

public class ValidationAppException : Exception
{
    public ValidationAppException(string message) : base(message) { }
}

public class ForbiddenAppException : Exception
{
    public ForbiddenAppException(string message) : base(message) { }
}
