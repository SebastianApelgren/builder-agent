namespace Abstractions.Models;

public enum AgentStatus
{
    Idle,
    Running,
    Paused,
    Completed,
    Error
}

public class AgentInput
{
    public string Message { get; set; } = string.Empty;
    public Dictionary<string, object> Context { get; set; } = new();
    public string? ExecutionId { get; set; }
}

public class AgentResult
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public string? ExecutionId { get; set; }
    public List<ToolCall> ToolCalls { get; set; } = new();
    public Dictionary<string, object> Context { get; set; } = new();
    public string? Error { get; set; }
}

public class AgentCapabilities
{
    public List<string> AvailableTools { get; set; } = new();
    public int MaxContextTokens { get; set; }
    public string[] SupportedLanguages { get; set; } = Array.Empty<string>();
}
