namespace Abstractions.Models;

public class ContextWindow
{
    public List<ContextItem> Items { get; set; } = new();
    public Dictionary<string, object> UsefulData { get; set; } = new();
    public int MaxTokens { get; set; } = 128000;
    public int CurrentTokens { get; set; }
}

public class ContextItem
{
    public ContextItemType Type { get; set; }
    public string Content { get; set; } = string.Empty;
    public Dictionary<string, object> Metadata { get; set; } = new();
}

public enum ContextItemType
{
    SystemMessage,
    UserMessage,
    AssistantMessage,
    ToolCall,
    ToolResult,
    Error,
    UsefulData,
    AvailableTools,
    CanonicalDatabase,
    DatabaseSchema,
    AssistantToolCalls
}
