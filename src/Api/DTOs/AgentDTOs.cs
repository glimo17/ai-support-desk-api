namespace Api.DTOs;

public record AgentTurnRequest(
    string Message,
    Guid ConversationId,
    Guid UserId
);

public record ToolInvocation(
    string ToolName,
    string Arguments,
    string Result
);

public record AgentTurnResponse(
    string Response,
    List<ToolInvocation> ToolsInvoked
);

public record AgentLogResponse(
    Guid Id,
    Guid ConversationId,
    string ToolName,
    string Arguments,
    string Result,
    DateTime CreatedAt
);

public record AgentLogListResponse(
    List<AgentLogResponse> Logs,
    int Total
);
