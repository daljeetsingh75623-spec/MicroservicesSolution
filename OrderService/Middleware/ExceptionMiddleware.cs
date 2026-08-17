using System.Net;
using System.Text.Json;
using OrderService.DTOs;
using OrderService.Services;

namespace OrderService.Middleware;

public class ExceptionMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<ExceptionMiddleware> _logger;

    public ExceptionMiddleware(RequestDelegate next, ILogger<ExceptionMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unhandled exception processing {Method} {Path}", context.Request.Method, context.Request.Path);
            await HandleAsync(context, ex);
        }
    }

    private static async Task HandleAsync(HttpContext context, Exception ex)
    {
        var (status, message) = ex switch
        {
            NotFoundAppException => (HttpStatusCode.NotFound, ex.Message),
            ValidationAppException => (HttpStatusCode.BadRequest, ex.Message),
            ForbiddenAppException => (HttpStatusCode.Forbidden, ex.Message),
            _ => (HttpStatusCode.InternalServerError, "An unexpected error occurred.")
        };

        context.Response.ContentType = "application/json";
        context.Response.StatusCode = (int)status;

        var payload = new ErrorResponse
        {
            Message = message,
            Detail = status == HttpStatusCode.InternalServerError ? null : ex.GetType().Name
        };

        await context.Response.WriteAsync(JsonSerializer.Serialize(payload));
    }
}
