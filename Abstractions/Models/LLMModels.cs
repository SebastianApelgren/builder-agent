namespace Abstractions.Models;

public class LLMRequest
{
    public string SystemPrompt { get; set; } = string.Empty;
    public string UserMessage { get; set; } = string.Empty;
    public List<ContextItem> Context { get; set; } = new();
    public Dictionary<string, object> UsefulData { get; set; } = new();
    public int MaxTokens { get; set; } = 4000;
    public double Temperature { get; set; } = 0.7;
}

public class LLMResponse
{
    public bool Success { get; set; }
    public string Content { get; set; } = string.Empty;
    public int TokensUsed { get; set; }
    public string? Error { get; set; }
}

public class ToolCallRequest
{
    public string SystemPrompt { get; set; } = string.Empty;
    public string UserMessage { get; set; } = string.Empty;
    public List<ContextItem> Context { get; set; } = new();
    public List<ToolSchema> AvailableTools { get; set; } = new();
    public Dictionary<string, object> UsefulData { get; set; } = new();
    public int MaxTokens { get; set; } = 4000;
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
