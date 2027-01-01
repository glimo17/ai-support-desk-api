namespace Api.DTOs;

public record ErrorResponse(
    string TraceId,
    ErrorDetails Error
);

public record ErrorDetails(
    string Code,
    string Message,
    string? Details = null
);

public record HealthResponse(
    string Status,
    DateTime Timestamp
);
