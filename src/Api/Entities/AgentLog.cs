namespace Api.Entities;

public class AgentLog
{
    public Guid Id { get; set; }
    public Guid ConversationId { get; set; }
    public required string ToolName { get; set; }
    public required string Arguments { get; set; }
    public required string Result { get; set; }
    public DateTime CreatedAt { get; set; }
}
