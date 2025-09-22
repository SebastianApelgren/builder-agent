using Abstractions.Interfaces;
using Abstractions.Models;
using RequirementsAgent.Models;
using RequirementsAgent.Services;

namespace RequirementsAgent.Services;

public class RequirementsAgentContextManager : IContextManager
{
    private readonly WorkspaceService _workspaceService;
    private readonly RequirementsFileService _fileService;
    private readonly SessionHistoryManager _sessionHistory;
    private readonly ChangeLogService _changeLogService;

    public RequirementsAgentContextManager(
        WorkspaceService workspaceService,
        RequirementsFileService fileService,
        SessionHistoryManager sessionHistory,
        ChangeLogService changeLogService)
    {
        _workspaceService = workspaceService;
        _fileService = fileService;
        _sessionHistory = sessionHistory;
        _changeLogService = changeLogService;
    }

    public async Task<ContextWindow> BuildContextAsync(string executionId)
    {
        var contextItems = new List<ContextItem>();
        var usefulData = new List<string>();

        // Add current requirements state
        var requirements = _fileService.LoadRequirements();
        var requirementsJson = System.Text.Json.JsonSerializer.Serialize(requirements, new System.Text.Json.JsonSerializerOptions
        {
            WriteIndented = true,
            PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase
        });

        contextItems.Add(new ContextItem
        {
            Type = ContextItemType.UsefulData,
            Content = requirementsJson,
            Timestamp = DateTime.UtcNow
        });

        usefulData.Add($"Current requirements file contains {requirements.Areas.Count} areas");
        usefulData.Add($"Total functional requirements: {requirements.Areas.Sum(a => a.FunctionalRequirements.Count)}");
        usefulData.Add($"Total non-functional requirements: {requirements.Areas.Sum(a => a.NonFunctionalRequirements.Count)}");

        // Add recent session history
        var recentHistory = _sessionHistory.GetRecentHistory(executionId, 20);
        foreach (var message in recentHistory)
        {
            var contextType = message.Type switch
            {
                MessageType.User => ContextItemType.UserMessage,
                MessageType.Assistant => ContextItemType.AssistantMessage,
                MessageType.ToolCall => ContextItemType.ToolCall,
                MessageType.ToolResult => ContextItemType.ToolResult,
                _ => ContextItemType.UsefulData
            };

            contextItems.Add(new ContextItem
            {
                Type = contextType,
                Content = message.Content,
                Timestamp = message.Timestamp,
                Metadata = new Dictionary<string, object>
                {
                    ["tool_name"] = message.ToolName ?? "",
                    ["tool_success"] = message.ToolSuccess?.ToString() ?? "",
                    ["tool_error"] = message.ToolError ?? ""
                }
            });
        }

        // Add recent changes
        var recentChanges = _changeLogService.GetAllChanges().TakeLast(10);
        foreach (var change in recentChanges)
        {
            contextItems.Add(new ContextItem
            {
                Type = ContextItemType.UsefulData,
                Content = $"{change.Action} {change.TargetType} {change.TargetId}: {change.Description}",
                Timestamp = DateTime.Parse(change.Timestamp),
                Metadata = new Dictionary<string, object>
                {
                    ["action"] = change.Action,
                    ["target_type"] = change.TargetType,
                    ["target_id"] = change.TargetId,
                    ["reason"] = change.Reason
                }
            });
        }

        // Add workspace information
        usefulData.Add($"Workspace: {_workspaceService.CurrentWorkspace}");
        usefulData.Add($"Requirements file: {_workspaceService.RequirementsFilePath}");
        usefulData.Add($"Changes file: {_workspaceService.ChangesFilePath}");

        var usefulDataDict = new Dictionary<string, object>();
        for (int i = 0; i < usefulData.Count; i++)
        {
            usefulDataDict[i.ToString()] = usefulData[i];
        }

        return new ContextWindow
        {
            Items = contextItems,
            UsefulData = usefulDataDict
        };
    }

    public async Task UpdateContextAfterToolCallsAsync(string executionId, List<ToolResult> toolResults)
    {
        // The context is rebuilt on each call, so no specific update is needed here
        // This method is kept for compatibility with the interface
        await Task.CompletedTask;
    }

    public Task<ContextWindow> BuildContextAsync(string executionId, int maxItems)
    {
        return BuildContextAsync(executionId);
    }

    public Task AddToContextAsync(string executionId, ContextItem item)
    {
        // Context is built dynamically, so no need to add items manually
        return Task.CompletedTask;
    }

    public Task CompactContextAsync(string executionId, int targetTokens)
    {
        // Context is built dynamically with limited items, so no need to compact
        return Task.CompletedTask;
    }

    public Task ClearContextAsync(string executionId)
    {
        // Context is built dynamically, so no need to clear
        return Task.CompletedTask;
    }
}
