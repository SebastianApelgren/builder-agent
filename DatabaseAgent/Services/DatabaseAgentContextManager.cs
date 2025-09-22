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
            Content = await LoadSystemPromptAsync(),
            Timestamp = DateTime.UtcNow
        });

        // 2. Available Tools
        context.Items.Add(new ContextItem
        {
            Type = ContextItemType.AvailableTools,
            Content = await BuildToolsDescriptionAsync(),
            Timestamp = DateTime.UtcNow
        });

        // 3. Canonical Database
        context.Items.Add(new ContextItem
        {
            Type = ContextItemType.CanonicalDatabase,
            Content = await GetCanonicalDatabaseAsync(),
            Timestamp = DateTime.UtcNow
        });

        // 4. Database Schema
        context.Items.Add(new ContextItem
        {
            Type = ContextItemType.DatabaseSchema,
            Content = await LoadDatabaseSchemaAsync(),
            Timestamp = DateTime.UtcNow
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

    public Task AddToContextAsync(string executionId, ContextItem item)
    {
        _sessionHistory.GetSessionHistory(executionId).Add(item);
        return Task.CompletedTask;
    }

    public Task CompactContextAsync(string executionId, int targetTokens)
    {
        var session = _sessionHistory.GetSessionHistory(executionId);
        var currentTokens = EstimateTokens(session);
        
        if (currentTokens <= targetTokens)
            return Task.CompletedTask;

        // Keep system prompt, tools, database, and schema
        // Remove oldest session items
        var itemsToKeep = session
            .Where(item => item.Type == ContextItemType.SystemMessage || 
                          item.Type == ContextItemType.AvailableTools ||
                          item.Type == ContextItemType.CanonicalDatabase ||
                          item.Type == ContextItemType.DatabaseSchema)
            .ToList();

        var sessionItems = session
            .Where(item => item.Type != ContextItemType.SystemMessage && 
                          item.Type != ContextItemType.AvailableTools &&
                          item.Type != ContextItemType.CanonicalDatabase &&
                          item.Type != ContextItemType.DatabaseSchema)
            .OrderByDescending(item => item.Timestamp)
            .ToList();

        var compactedItems = new List<ContextItem>();
        var currentTokenCount = EstimateTokens(itemsToKeep);

        foreach (var item in sessionItems)
        {
            var itemTokens = EstimateTokens(new List<ContextItem> { item });
            if (currentTokenCount + itemTokens <= targetTokens)
            {
                compactedItems.Add(item);
                currentTokenCount += itemTokens;
            }
            else
            {
                break;
            }
        }

        session.Clear();
        session.AddRange(itemsToKeep);
        session.AddRange(compactedItems.OrderBy(item => item.Timestamp));
        
        return Task.CompletedTask;
    }

    public Task ClearContextAsync(string executionId)
    {
        _sessionHistory.ClearSession(executionId);
        return Task.CompletedTask;
    }

    public async Task UpdateContextAfterToolCallsAsync(string executionId, List<ToolResult> results)
    {
        // Update canonical database if any tool calls succeeded
        var hasSuccessfulCalls = results.Any(r => r.Success);
        if (hasSuccessfulCalls)
        {
            // Update the canonical database context item
            var session = _sessionHistory.GetSessionHistory(executionId);
            var dbItem = session.FirstOrDefault(item => item.Type == ContextItemType.CanonicalDatabase);
            if (dbItem != null)
            {
                dbItem.Content = await GetCanonicalDatabaseAsync();
                dbItem.Timestamp = DateTime.UtcNow;
            }
        }

        // Remove resolved errors
        _sessionHistory.RemoveResolvedErrors(executionId);
    }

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

    private Task<string> BuildToolsDescriptionAsync()
    {
        return Task.FromResult("""
        ## Tillgängliga verktyg

        ### 1. create_application_with_groups_tool
        **Beskrivning:** Skapa en ny applikation med tomma grupper. Detta är ett snabbare och mer tillförlitligt tillvägagångssätt än att skapa allt på en gång.
        
        **Parametrar:**
        - app_name (string): Namn på den nya applikationen
        - description (string): Beskrivning av applikationen
        - group_names (array): Lista med gruppnamn att skapa (grupper kommer att vara tomma initialt)
        
        **Exempel:**
        ```json
        {
          "app_name": "GymManagement",
          "description": "System för gymhantering",
          "group_names": ["Members", "Classes", "Instructors"]
        }
        ```

        ### 2. add_content_to_group_tool
        **Beskrivning:** Lägg till komplett innehåll (klasser, attribut, relationer, kluster) till en befintlig grupp. Detta gör det möjligt att fylla en grupp som skapades tom.
        
        **Parametrar:**
        - app_name (string): Namn på applikationen
        - group_name (string): Namn på gruppen att fylla
        - classes_json (string): JSON-sträng innehållande en array av klassstrukturer med fullständigt innehåll
        
        **Exempel:**
        ```json
        {
          "app_name": "GymManagement",
          "group_name": "Members",
          "classes_json": "[{\"name\": \"Member\", \"attributes\": [{\"name\": \"name\", \"type\": 7}]}]"
        }
        ```

        ### 3. add_group_to_application_tool
        **Beskrivning:** Lägg till en ny tom grupp till en befintlig applikation. Detta gör det möjligt för agenten att utöka applikationer med ytterligare grupper vid behov.
        
        **Parametrar:**
        - app_name (string): Namn på applikationen att lägga till gruppen till
        - group_name (string): Namn på den nya gruppen
        - description (string): Valfri beskrivning av gruppen (standard: "Group for {group_name}")
        
        **Exempel:**
        ```json
        {
          "app_name": "GymManagement",
          "group_name": "Payments",
          "description": "Grupp för betalningshantering"
        }
        ```

        ### 4. add_attributes_to_class_tool
        **Beskrivning:** Lägg till flera attribut till en specifik klass från en JSON-sträng. Detta gör det möjligt att lägga till flera attribut samtidigt för bättre effektivitet.
        
        **Parametrar:**
        - app_name (string): Namn på applikationen
        - group_name (string): Namn på gruppen
        - class_name (string): Namn på klassen att lägga till attribut till
        - attributes_json (string): JSON-sträng innehållande en array av attributstrukturer
        
        **Exempel:**
        ```json
        {
          "app_name": "GymManagement",
          "group_name": "Members",
          "class_name": "Member",
          "attributes_json": "[{\"name\": \"email\", \"type\": 7, \"size\": 255}]"
        }
        ```

        ### 5. add_relations_to_class_tool
        **Beskrivning:** Lägg till flera utgående relationer till en specifik klass från en JSON-sträng. Inkommande relationer genereras automatiskt för varje utgående relation som skapas. Detta gör det möjligt att lägga till flera relationer samtidigt för bättre effektivitet.
        
        **Parametrar:**
        - app_name (string): Namn på applikationen
        - group_name (string): Namn på gruppen
        - class_name (string): Namn på klassen att lägga till relationer till
        - relations_json (string): JSON-sträng innehållande en array av utgående relationsstrukturer
        
        **Exempel:**
        ```json
        {
          "app_name": "GymManagement",
          "group_name": "Members",
          "class_name": "Member",
          "relations_json": "[{\"out_name\": \"BookedClasses\", \"out_class\": \"WorkoutClass\"}]"
        }
        ```

        ### 6. add_clusters_to_class_tool
        **Beskrivning:** Lägg till flera kluster till en specifik klass från en JSON-sträng. Detta gör det möjligt att lägga till flera kluster samtidigt för bättre effektivitet.
        
        **Parametrar:**
        - app_name (string): Namn på applikationen
        - group_name (string): Namn på gruppen
        - class_name (string): Namn på klassen att lägga till kluster till
        - clusters_json (string): JSON-sträng innehållande en array av klusterstrukturer
        
        **Exempel:**
        ```json
        {
          "app_name": "GymManagement",
          "group_name": "Members",
          "class_name": "Member",
          "clusters_json": "[{\"name\": \"ContactInfo\", \"description\": \"Kontaktinformation\"}]"
        }
        ```

        **Viktigt:** Du kan använda flera verktyg samtidigt genom att skicka flera tool calls i samma svar. Detta är mer effektivt än att göra separata anrop.
        """);
    }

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

    private string GetCurrentUserQuery(string executionId)
    {
        var session = _sessionHistory.GetSessionHistory(executionId);
        var lastUserMessage = session
            .Where(item => item.Type == ContextItemType.UserMessage)
            .OrderByDescending(item => item.Timestamp)
            .FirstOrDefault();
        
        return lastUserMessage?.Content ?? string.Empty;
    }

    private int EstimateTokens(List<ContextItem> items)
    {
        var totalChars = items.Sum(item => item.Content.Length);
        // Simple estimation: ~4 characters per token
        return totalChars / 4;
    }
}
