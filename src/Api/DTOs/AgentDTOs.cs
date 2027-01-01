namespace Api.DTOs;

public record AgentTurnRequest(
    string Message,
    Guid ConversationId,
    Guid UserId
);

public record ToolInvocation(
    string ToolName,
    string Arguments,
    string ResultSummary
);

public record AgentTurnResponse(
    Guid ConversationId,
    string Reply,
    List<ToolInvocation> ToolInvocations,
    DateTime CreatedAt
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
