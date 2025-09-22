namespace Abstractions.Models;

public class ExecutionState
{
    public string ExecutionId { get; set; } = string.Empty;
    public string AgentId { get; set; } = string.Empty;
    public AgentStatus Status { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? LastModified { get; set; }
    public List<ContextItem> Context { get; set; } = new();
    public Dictionary<string, object> Metadata { get; set; } = new();
}
