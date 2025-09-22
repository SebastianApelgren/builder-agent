using Microsoft.Extensions.Logging;

namespace RequirementsAgent.Services;

public class ToolCallLoggingService
{
    private readonly ILogger<ToolCallLoggingService> _logger;
    private readonly List<ToolCallLogEntry> _logs = new();

    public ToolCallLoggingService(ILogger<ToolCallLoggingService> logger)
    {
        _logger = logger;
    }

    public void LogToolCall(string executionId, string toolName, Dictionary<string, object> parameters, DateTime timestamp)
    {
        var logEntry = new ToolCallLogEntry
        {
            Id = Guid.NewGuid().ToString(),
            ExecutionId = executionId,
            ToolName = toolName,
            Parameters = parameters,
            StartTime = timestamp,
            Status = "Started"
        };

        _logs.Add(logEntry);
        
        _logger.LogInformation("Tool call started: {ToolName} for execution {ExecutionId}", toolName, executionId);
    }

    public void LogToolResult(string executionId, string toolName, bool success, object? data, string? error, DateTime timestamp)
    {
        var logEntry = _logs.FirstOrDefault(l => l.ExecutionId == executionId && l.ToolName == toolName && l.Status == "Started");
        
        if (logEntry != null)
        {
            logEntry.EndTime = timestamp;
            logEntry.Status = success ? "Completed" : "Failed";
            logEntry.ResultData = data;
            logEntry.Error = error;
            logEntry.Duration = logEntry.EndTime - logEntry.StartTime;
        }

        if (success)
        {
            _logger.LogInformation("Tool call completed: {ToolName} for execution {ExecutionId}", toolName, executionId);
        }
        else
        {
            _logger.LogError("Tool call failed: {ToolName} for execution {ExecutionId}. Error: {Error}", toolName, executionId, error);
        }
    }

    public List<ToolCallLogEntry> GetExecutionLogs(string executionId)
    {
        return _logs.Where(l => l.ExecutionId == executionId).ToList();
    }

    public List<ToolCallLogEntry> GetAllLogs()
    {
        return _logs.ToList();
    }

    public void ClearLogs()
    {
        _logs.Clear();
    }
}

public class ToolCallLogEntry
{
    public string Id { get; set; } = string.Empty;
    public string ExecutionId { get; set; } = string.Empty;
    public string ToolName { get; set; } = string.Empty;
    public Dictionary<string, object> Parameters { get; set; } = new();
    public DateTime StartTime { get; set; }
    public DateTime? EndTime { get; set; }
    public TimeSpan? Duration { get; set; }
    public string Status { get; set; } = string.Empty;
    public object? ResultData { get; set; }
    public string? Error { get; set; }
}
