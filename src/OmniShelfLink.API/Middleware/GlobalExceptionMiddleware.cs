using System.Net;
using System.Text.Json;

namespace OmniShelfLink.API.Middleware;

public class GlobalExceptionMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<GlobalExceptionMiddleware> _logger;

    public GlobalExceptionMiddleware(RequestDelegate next,
        ILogger<GlobalExceptionMiddleware> logger)
    {
        _next   = next;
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
            _logger.LogError(ex, "Unhandled exception: {Message}", ex.Message);
            await HandleExceptionAsync(context, ex);
        }
    }

    private static Task HandleExceptionAsync(HttpContext context, Exception ex)
    {
        var (statusCode, errorCode) = ex switch
        {
            InsufficientStockException    => (HttpStatusCode.Conflict,            "INSUFFICIENT_STOCK"),
            DispatchRuleViolationException => (HttpStatusCode.UnprocessableEntity, "DISPATCH_RULE_VIOLATION"),
            ConcurrentClaimException      => (HttpStatusCode.Conflict,            "CONCURRENT_CLAIM_REJECTED"),
            KeyNotFoundException          => (HttpStatusCode.NotFound,            "RESOURCE_NOT_FOUND"),
            InvalidOperationException     => (HttpStatusCode.BadRequest,          "INVALID_OPERATION"),
            FluentValidation.ValidationException => (HttpStatusCode.BadRequest,   "VALIDATION_FAILED"),
            _                             => (HttpStatusCode.InternalServerError, "INTERNAL_ERROR")
        };

        var response = new
        {
            error     = errorCode,
            message   = ex.Message,
            timestamp = DateTime.UtcNow
        };

        context.Response.ContentType = "application/json";
        context.Response.StatusCode  = (int)statusCode;

        return context.Response.WriteAsync(
            JsonSerializer.Serialize(response,
                new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase }));
    }
}
