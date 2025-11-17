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

    public async Task<ContextWindow> BuildContextAsync(string executionId, int maxTokens = 128000)
    {
        var contextItems = new List<ContextItem>();
        var usefulData = new List<string>();

        // 1) System Prompt
        contextItems.Add(new ContextItem
        {
            Type = ContextItemType.SystemMessage,
            Content = await LoadSystemPromptAsync()
        });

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
            Content = requirementsJson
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

        // Add requirements schema JSON as system message (authoritative schema reference)
        var schemaJson = LoadRequirementsSchemaJson();
        if (!string.IsNullOrWhiteSpace(schemaJson))
        {
            contextItems.Add(new ContextItem
            {
                Type = ContextItemType.SystemMessage,
                Content = $"requirementsSchema (JSON):\n{schemaJson}"
            });
        }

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

    private Task<string> LoadSystemPromptAsync()
    {
        // Try multiple possible paths for the system prompt
        var possiblePaths = new[]
        {
            // Relative to current working directory
            Path.Combine("RequirementsAgent", "Prompts", "SystemPrompt.md"),
            // Relative to application base directory
            Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "RequirementsAgent", "Prompts", "SystemPrompt.md"),
            // Go up from bin/Debug/net8.0 to source directory
            Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..", "..", "..", "Prompts", "SystemPrompt.md"),
            // Alternative: go up to solution root then to project
            Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..", "..", "..", "..", "RequirementsAgent", "Prompts", "SystemPrompt.md"),
            // Absolute path from current directory
            Path.GetFullPath(Path.Combine("RequirementsAgent", "Prompts", "SystemPrompt.md"))
        };

        foreach (var path in possiblePaths)
        {
            if (File.Exists(path))
            {
                return File.ReadAllTextAsync(path);
            }
        }
        return Task.FromResult("# RequirementsAgent System Prompt\n\n[System prompt not found]");
    }

    private string LoadRequirementsSchemaJson()
    {
        try
        {
            var currentDir = Environment.CurrentDirectory;
            var projectRoot = currentDir;
            if (currentDir.EndsWith("bin\\Debug\\net8.0") || currentDir.EndsWith("bin/Debug/net8.0"))
            {
                projectRoot = Path.GetFullPath(Path.Combine(currentDir, "..", "..", ".."));
            }
            var schemaPath = Path.Combine(projectRoot, "Data", "schema_requirements.json");
            if (File.Exists(schemaPath))
            {
                return File.ReadAllText(schemaPath);
            }
        }
        catch { }
        return string.Empty;
    }
}
