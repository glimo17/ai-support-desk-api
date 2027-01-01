using Api.DTOs;
using System.Text.Json;

namespace Api.Middleware;

public class ApiKeyAuthenticationMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<ApiKeyAuthenticationMiddleware> _logger;
    private const string ApiKeyHeaderName = "X-Api-Key";

    public ApiKeyAuthenticationMiddleware(RequestDelegate next, ILogger<ApiKeyAuthenticationMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        var path = context.Request.Path.Value ?? string.Empty;

        // Skip authentication for health endpoint
        if (path.Equals("/health", StringComparison.OrdinalIgnoreCase))
        {
            await _next(context);
            return;
        }

        // Apply authentication only to /api/v1/* endpoints
        if (!path.StartsWith("/api/v1/", StringComparison.OrdinalIgnoreCase))
        {
            await _next(context);
            return;
        }

        // Check for API key in header
        if (!context.Request.Headers.TryGetValue(ApiKeyHeaderName, out var extractedApiKey))
        {
            _logger.LogWarning("Missing API key for request to {Path}", path);
            await WriteUnauthorizedResponse(context, "API key is missing");
            return;
        }

        // Get expected API key from environment variable
        var expectedApiKey = Environment.GetEnvironmentVariable("DEV_API_KEY");
        
        if (string.IsNullOrEmpty(expectedApiKey))
        {
            _logger.LogError("DEV_API_KEY environment variable is not configured");
            await WriteUnauthorizedResponse(context, "API authentication is not configured");
            return;
        }

        // Validate API key
        if (!expectedApiKey.Equals(extractedApiKey.ToString()))
        {
            _logger.LogWarning("Invalid API key for request to {Path}", path);
            await WriteUnauthorizedResponse(context, "Invalid API key");
            return;
        }

        await _next(context);
    }

    private static async Task WriteUnauthorizedResponse(HttpContext context, string message)
    {
        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        context.Response.ContentType = "application/json";

        var errorResponse = new ErrorResponse(
            TraceId: context.TraceIdentifier,
            Error: new ErrorDetails(
                Code: "AUTH_ERROR",
                Message: message
            )
        );

        var json = JsonSerializer.Serialize(errorResponse, new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        });

        await context.Response.WriteAsync(json);
    }
}
