using Abstractions.Models;

namespace RequirementsAgent.Services;

public class SessionHistoryManager
{
    private readonly Dictionary<string, List<SessionMessage>> _sessionHistories = new();

    public void AddUserMessage(string executionId, string message)
    {
        EnsureSessionExists(executionId);
        _sessionHistories[executionId].Add(new SessionMessage
        {
            Type = MessageType.User,
            Content = message,
            Timestamp = DateTime.UtcNow
        });
    }

    public void AddAssistantMessage(string executionId, string message)
    {
        EnsureSessionExists(executionId);
        _sessionHistories[executionId].Add(new SessionMessage
        {
            Type = MessageType.Assistant,
            Content = message,
            Timestamp = DateTime.UtcNow
        });
    }

    public void AddToolCall(string executionId, string toolName, Dictionary<string, object> parameters)
    {
        EnsureSessionExists(executionId);
        _sessionHistories[executionId].Add(new SessionMessage
        {
            Type = MessageType.ToolCall,
            Content = $"Tool: {toolName}",
            ToolName = toolName,
            ToolParameters = parameters,
            Timestamp = DateTime.UtcNow
        });
    }

    public void AddToolResult(string executionId, string toolName, bool success, object? data, string? error)
    {
        EnsureSessionExists(executionId);
        _sessionHistories[executionId].Add(new SessionMessage
        {
            Type = MessageType.ToolResult,
            Content = $"Tool Result: {toolName} - {(success ? "Success" : "Failed")}",
            ToolName = toolName,
            ToolSuccess = success,
            ToolData = data,
            ToolError = error,
            Timestamp = DateTime.UtcNow
        });
    }

    public List<SessionMessage> GetSessionHistory(string executionId)
    {
        return _sessionHistories.TryGetValue(executionId, out var history) ? history : new List<SessionMessage>();
    }

    public List<SessionMessage> GetRecentHistory(string executionId, int count = 10)
    {
        var history = GetSessionHistory(executionId);
        return history.TakeLast(count).ToList();
    }

    private void EnsureSessionExists(string executionId)
    {
        if (!_sessionHistories.ContainsKey(executionId))
        {
            _sessionHistories[executionId] = new List<SessionMessage>();
        }
    }

    public void ClearSession(string executionId)
    {
        _sessionHistories.Remove(executionId);
    }
}

public class SessionMessage
{
    public MessageType Type { get; set; }
    public string Content { get; set; } = string.Empty;
    public string? ToolName { get; set; }
    public Dictionary<string, object>? ToolParameters { get; set; }
    public bool? ToolSuccess { get; set; }
    public object? ToolData { get; set; }
    public string? ToolError { get; set; }
    public DateTime Timestamp { get; set; }
}

public enum MessageType
{
    User,
    Assistant,
    ToolCall,
    ToolResult
}
