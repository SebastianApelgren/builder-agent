namespace Abstractions.Models;

public class ToolCallRequest
{
    public List<ContextItem> Context { get; set; } = new();
    public List<ToolSchema> AvailableTools { get; set; } = new();
    public Dictionary<string, object> UsefulData { get; set; } = new();
    public int MaxTokens { get; set; } = 128000;
    public double Temperature { get; set; } = 1.0;
}

public class ToolCallResponse
{
    public bool Success { get; set; }
    public string Content { get; set; } = string.Empty;
    public List<ToolCall> ToolCalls { get; set; } = new();
    public int TokensUsed { get; set; }
    public string? Error { get; set; }
}
