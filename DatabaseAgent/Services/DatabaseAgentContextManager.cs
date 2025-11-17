using Abstractions.Interfaces;
using Abstractions.Models;
using DatabaseAgent.Services;
using System.Text.Json;

namespace DatabaseAgent.Services;

public class DatabaseAgentContextManager : IContextManager
{
    private readonly WorkspaceService _workspaceService;
    private readonly DatabaseFileService _fileService;
    private readonly SessionHistoryManager _sessionHistory;
    private readonly JsonSerializerOptions _jsonOptions;

    public DatabaseAgentContextManager(
        WorkspaceService workspaceService,
        DatabaseFileService fileService,
        SessionHistoryManager sessionHistory)
    {
        _workspaceService = workspaceService;
        _fileService = fileService;
        _sessionHistory = sessionHistory;
        _jsonOptions = new JsonSerializerOptions
        {
            WriteIndented = true,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        };
    }

    public async Task<ContextWindow> BuildContextAsync(string executionId, int maxTokens = 128000)
    {
        var context = new ContextWindow
        {
            Items = new List<ContextItem>(),
            MaxTokens = maxTokens
        };

        // 1. System Prompt
        context.Items.Add(new ContextItem
        {
            Type = ContextItemType.SystemMessage,
            Content = await LoadSystemPromptAsync()
        });

        // 2. Available Tools - now rendered in provider from schemas

        // 3. Canonical Database
        context.Items.Add(new ContextItem
        {
            Type = ContextItemType.CanonicalDatabase,
            Content = await GetCanonicalDatabaseAsync()
        });

        // 4. Database Schema
        context.Items.Add(new ContextItem
        {
            Type = ContextItemType.DatabaseSchema,
            Content = await LoadDatabaseSchemaAsync()
        });

        // 5. Assistant Tool Calls + Results (from current session)
        var sessionHistory = _sessionHistory.GetSessionHistory(executionId);
        foreach (var item in sessionHistory)
        {
            context.Items.Add(item);
        }

        // Calculate current tokens
        context.CurrentTokens = EstimateTokens(context.Items);

        return context;
    }

    // No post-update hook needed; context is rebuilt on each call

    private Task<string> LoadSystemPromptAsync()
    {
        // Try multiple possible paths for the system prompt
        var possiblePaths = new[]
        {
            // Relative to current working directory
            Path.Combine("DatabaseAgent", "Prompts", "SystemPrompt.md"),
            // Relative to application base directory
            Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "DatabaseAgent", "Prompts", "SystemPrompt.md"),
            // Go up from bin/Debug/net8.0 to source directory
            Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..", "..", "..", "Prompts", "SystemPrompt.md"),
            // Alternative: go up to project root and then to DatabaseAgent
            Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..", "..", "..", "..", "DatabaseAgent", "Prompts", "SystemPrompt.md"),
            // Absolute path from current directory
            Path.GetFullPath(Path.Combine("DatabaseAgent", "Prompts", "SystemPrompt.md"))
        };

        foreach (var path in possiblePaths)
        {
            if (File.Exists(path))
            {
                return File.ReadAllTextAsync(path);
            }
        }
        return Task.FromResult("# DatabaseAgent System Prompt\n\n[System prompt not found]");
    }

    // Removed hard-coded tools description; provider renders from schemas

    private async Task<string> GetCanonicalDatabaseAsync()
    {
        try
        {
            if (_fileService.DatabaseExists())
            {
                var database = await _fileService.LoadDatabaseAsync();
                return JsonSerializer.Serialize(database, _jsonOptions);
            }
            return "{}";
        }
        catch (Exception ex)
        {
            return $"Error loading database: {ex.Message}";
        }
    }

    private async Task<string> LoadDatabaseSchemaAsync()
    {
        // Try multiple possible paths for the database schema
        var possiblePaths = new[]
        {
            // Relative to current working directory
            Path.Combine("DatabaseAgent", "Data", "DatabaseSchema.json"),
            // Relative to application base directory
            Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "DatabaseAgent", "Data", "DatabaseSchema.json"),
            // Go up from bin/Debug/net8.0 to source directory
            Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..", "..", "..", "Data", "DatabaseSchema.json"),
            // Alternative: go up to project root and then to DatabaseAgent
            Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..", "..", "..", "..", "DatabaseAgent", "Data", "DatabaseSchema.json"),
            // Absolute path from current directory
            Path.GetFullPath(Path.Combine("DatabaseAgent", "Data", "DatabaseSchema.json"))
        };

        foreach (var path in possiblePaths)
        {
            if (File.Exists(path))
            {
                return await File.ReadAllTextAsync(path);
            }
        }
        return "{}";
    }

    // Removed unused GetCurrentUserQuery

    private int EstimateTokens(List<ContextItem> items)
    {
        var totalChars = items.Sum(item => item.Content.Length);
        // Simple estimation: ~4 characters per token
        return totalChars / 4;
    }
}
