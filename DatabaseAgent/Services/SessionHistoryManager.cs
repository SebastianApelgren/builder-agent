using Abstractions.Models;
using System.Text.Json;

namespace DatabaseAgent.Services;

public class SessionHistoryManager
{
    private readonly Dictionary<string, List<ContextItem>> _sessionHistory = new();
    private readonly JsonSerializerOptions _jsonOptions;

    public SessionHistoryManager()
    {
        _jsonOptions = new JsonSerializerOptions
        {
            WriteIndented = true,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        };
    }

    public void AddToolCall(string executionId, string toolName, Dictionary<string, object> parameters)
    {
        var session = GetOrCreateSession(executionId);
        session.Add(new ContextItem
        {
            Type = ContextItemType.AssistantToolCalls,
            Content = $"Tool Call: {toolName}\nParameters: {JsonSerializer.Serialize(parameters, _jsonOptions)}",
            Timestamp = DateTime.UtcNow
        });
    }

    public void AddToolResult(string executionId, string toolName, bool success, object? result, string? error = null)
    {
        var session = GetOrCreateSession(executionId);
        string content;
        
        if (success)
        {
            // For successful operations, store minimal data to avoid flooding the chat
            content = GetMinimalSuccessContent(toolName, result);
        }
        else
        {
            // For errors, keep full error details so the agent can see exactly what went wrong
            content = $"Result: ERROR\nTool: {toolName}\nError: {error}";
        }
            
        session.Add(new ContextItem
        {
            Type = success ? ContextItemType.ToolResult : ContextItemType.Error,
            Content = content,
            Timestamp = DateTime.UtcNow
        });
    }

    private string GetMinimalSuccessContent(string toolName, object? result)
    {
        return toolName switch
        {
            "send_message_to_user_tool" => $"Result: SUCCESS\nTool: {toolName}\nMessage sent successfully",
            "create_application_with_groups_tool" => $"Result: SUCCESS\nTool: {toolName}\nApplication created with groups",
            "add_content_to_group_tool" => $"Result: SUCCESS\nTool: {toolName}\nContent added to group",
            "add_group_to_application_tool" => $"Result: SUCCESS\nTool: {toolName}\nGroup added to application",
            "add_attributes_to_class_tool" => $"Result: SUCCESS\nTool: {toolName}\nAttributes added to class",
            "add_relations_to_class_tool" => $"Result: SUCCESS\nTool: {toolName}\nRelations added to class",
            "add_clusters_to_class_tool" => $"Result: SUCCESS\nTool: {toolName}\nClusters added to class",
            _ => $"Result: SUCCESS\nTool: {toolName}\nOperation completed successfully"
        };
    }

    public void AddUserMessage(string executionId, string message)
    {
        var session = GetOrCreateSession(executionId);
        session.Add(new ContextItem
        {
            Type = ContextItemType.UserMessage,
            Content = message,
            Timestamp = DateTime.UtcNow
        });
    }

    public void AddAssistantMessage(string executionId, string message)
    {
        var session = GetOrCreateSession(executionId);
        session.Add(new ContextItem
        {
            Type = ContextItemType.AssistantMessage,
            Content = message,
            Timestamp = DateTime.UtcNow
        });
    }

    public void RemoveResolvedErrors(string executionId)
    {
        var session = GetOrCreateSession(executionId);
        // Remove error items that have been resolved by successful tool calls
        session.RemoveAll(item => item.Type == ContextItemType.Error);
    }

    public List<ContextItem> GetSessionHistory(string executionId)
    {
        return GetOrCreateSession(executionId).ToList();
    }

    public void ClearSession(string executionId)
    {
        if (_sessionHistory.ContainsKey(executionId))
        {
            _sessionHistory.Remove(executionId);
        }
    }

    public bool HasSession(string executionId)
    {
        return _sessionHistory.ContainsKey(executionId);
    }

    private List<ContextItem> GetOrCreateSession(string executionId)
    {
        if (!_sessionHistory.ContainsKey(executionId))
        {
            _sessionHistory[executionId] = new List<ContextItem>();
        }
        return _sessionHistory[executionId];
    }

    public int GetSessionItemCount(string executionId)
    {
        return GetOrCreateSession(executionId).Count;
    }

    public List<ContextItem> GetRecentItems(string executionId, int count = 10)
    {
        var session = GetOrCreateSession(executionId);
        return session
            .OrderByDescending(item => item.Timestamp)
            .Take(count)
            .OrderBy(item => item.Timestamp)
            .ToList();
    }
}
