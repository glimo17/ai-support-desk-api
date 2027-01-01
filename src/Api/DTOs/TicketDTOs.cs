namespace Api.DTOs;

public record CreateTicketRequest(
    string Title,
    string Description,
    string Priority,
    Guid UserId,
    string Status = "Open"
);

public record UpdateTicketStatusRequest(
    string Status
);

public record TicketResponse(
    Guid Id,
    string Title,
    string Description,
    string Status,
    string Priority,
    Guid UserId,
    DateTime CreatedAt,
    DateTime UpdatedAt
);

public record TicketQuery(
    string? Status = null,
    string? Priority = null,
    Guid? UserId = null,
    int Page = 1,
    int PageSize = 20
);

public record TicketListResponse(
    List<TicketResponse> Tickets,
    int Total,
    int Page,
    int PageSize
);
