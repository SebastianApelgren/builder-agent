using System.Text.Json.Serialization;

namespace Abstractions.Models;

public class ToolSchema
{
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public Dictionary<string, object> Parameters { get; set; } = new();
}

public class ToolInput
{
    public string ToolName { get; set; } = string.Empty;
    public Dictionary<string, object> Parameters { get; set; } = new();
    public string? ExecutionId { get; set; }
}

public class ToolResult
{
    public bool Success { get; set; }
    public string ToolName { get; set; } = string.Empty;
    public object? Data { get; set; }
    public string? Error { get; set; }
    public string? ExecutionId { get; set; }
}

public class ToolCall
{
    [JsonPropertyName("tool_name")]
    public string ToolName { get; set; } = string.Empty;
    public Dictionary<string, object> Parameters { get; set; } = new();
    public string? CallId { get; set; }
}
