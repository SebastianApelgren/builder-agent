using Microsoft.Extensions.Logging;
using System.Collections.Concurrent;

namespace DatabaseAgent.Services;

public class ToolCallLoggingService
{
    private readonly ILogger<ToolCallLoggingService> _logger;
    private readonly ConcurrentDictionary<string, List<ToolCallLogEntry>> _executionLogs = new();

    public ToolCallLoggingService(ILogger<ToolCallLoggingService> logger)
    {
        _logger = logger;
    }

    public void LogToolCall(string executionId, string toolName, object parameters, DateTime timestamp)
    {
        var logEntry = new ToolCallLogEntry
        {
            ExecutionId = executionId,
            ToolName = toolName,
            Parameters = parameters,
            Timestamp = timestamp,
            Status = ToolCallStatus.Started
        };

        _executionLogs.AddOrUpdate(executionId, 
            new List<ToolCallLogEntry> { logEntry },
            (key, existing) => 
            {
                existing.Add(logEntry);
                return existing;
            });

        _logger.LogInformation("Tool call started: {ToolName} for execution {ExecutionId}", toolName, executionId);
    }

    public void LogToolResult(string executionId, string toolName, bool success, object? result, string? error, DateTime timestamp)
    {
        var executionLogs = _executionLogs.GetValueOrDefault(executionId, new List<ToolCallLogEntry>());
        var logEntry = executionLogs.LastOrDefault(e => e.ToolName == toolName && e.Status == ToolCallStatus.Started);
        
        if (logEntry != null)
        {
            logEntry.Status = success ? ToolCallStatus.Completed : ToolCallStatus.Failed;
            logEntry.Result = result;
            logEntry.Error = error;
            logEntry.CompletedAt = timestamp;
        }

        _logger.LogInformation("Tool call {Status}: {ToolName} for execution {ExecutionId}", 
            success ? "completed" : "failed", toolName, executionId);
    }

    public List<ToolCallLogEntry> GetExecutionLogs(string executionId)
    {
        return _executionLogs.GetValueOrDefault(executionId, new List<ToolCallLogEntry>());
    }

    public void ClearExecutionLogs(string executionId)
    {
        _executionLogs.TryRemove(executionId, out _);
    }
}

public class ToolCallLogEntry
{
    public string ExecutionId { get; set; } = string.Empty;
    public string ToolName { get; set; } = string.Empty;
    public object Parameters { get; set; } = new();
    public DateTime Timestamp { get; set; }
    public ToolCallStatus Status { get; set; }
    public object? Result { get; set; }
    public string? Error { get; set; }
    public DateTime? CompletedAt { get; set; }
}

public enum ToolCallStatus
{
    Started,
    Completed,
    Failed
}
