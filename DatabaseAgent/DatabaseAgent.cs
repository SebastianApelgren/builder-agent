using Abstractions.Base;
using Abstractions.Interfaces;
using Abstractions.Models;
using DatabaseAgent.Configuration;
using DatabaseAgent.Services;
using DatabaseAgent.Tools;
using System.Text.Json;

namespace DatabaseAgent;

public class DatabaseAgent : BaseAgent
{
    private readonly List<ITool> _tools;
    private readonly SessionHistoryManager _sessionHistory;
    private readonly ToolCallLoggingService _toolCallLogger;
    private readonly OpenAIConfig _config;

    public DatabaseAgent(
        ILLMProvider llmProvider,
        IContextManager contextManager,
        IExecutionState executionState,
        WorkspaceService workspaceService,
        DatabaseFileService fileService,
        ChangeLogService changeLogService,
        IdGenerationService idService,
        JsonValidationService validationService,
        SessionHistoryManager sessionHistory,
        ToolCallLoggingService toolCallLogger,
        OpenAIConfig config) 
        : base(llmProvider, contextManager, executionState)
    {
        _sessionHistory = sessionHistory;
        _toolCallLogger = toolCallLogger;
        _config = config;
        
        // Initialize tools
        _tools = new List<ITool>
        {
            new CreateApplicationWithGroupsTool(fileService, changeLogService, idService, validationService),
            new AddContentToGroupTool(fileService, changeLogService, idService, validationService),
            new AddGroupToApplicationTool(fileService, changeLogService, idService, validationService),
            new AddAttributesToClassTool(fileService, changeLogService, idService, validationService),
            new AddRelationsToClassTool(fileService, changeLogService, idService, validationService),
            new AddClustersToClassTool(fileService, changeLogService, idService, validationService),
            new SendMessageToUserTool(validationService)
        };

        // Initialize workspace
        workspaceService.InitializeDatabase();
    }

    public override string Id => "database-agent";
    public override string Name => "DatabaseAgent";

    public override async Task<AgentResult> ProcessAsync(AgentInput input, CancellationToken cancellationToken = default)
    {
        try
        {
            Status = AgentStatus.Running;

            // Use consistent execution ID for the entire conversation
            var executionId = input.ExecutionId ?? Guid.NewGuid().ToString();

            // Add user message to session history
            _sessionHistory.AddUserMessage(executionId, input.Message);

            // Build context window
            ContextWindow contextWindow = await _contextManager.BuildContextAsync(executionId);

            // Generate tool calls using LLM
            ToolCallRequest toolCallRequest = new ToolCallRequest
            {
                Context = contextWindow.Items,
                AvailableTools = _tools.Select(t => t.Schema).ToList(),
                UsefulData = contextWindow.UsefulData,
                MaxTokens = _config.MaxTokens,
                Temperature = _config.Temperature
            };

            ToolCallResponse toolCallResponse = await _llmProvider.GenerateToolCallsAsync(toolCallRequest, cancellationToken);

            if (!toolCallResponse.Success)
            {
                Status = AgentStatus.Error;
                return new AgentResult
                {
                    Success = false,
                    Error = toolCallResponse.Error,
                    ExecutionId = executionId
                };
            }

            // Execute tool calls
            var toolResults = new List<ToolResult>();

            foreach (var toolCall in toolCallResponse.ToolCalls)
            {
                var tool = _tools.FirstOrDefault(t => t.Name == toolCall.ToolName);
                if (tool != null)
                {
                    // Log tool call start
                    _toolCallLogger.LogToolCall(executionId, toolCall.ToolName, toolCall.Parameters, DateTime.UtcNow);

                    // Add tool call to session history
                    _sessionHistory.AddToolCall(executionId, toolCall.ToolName, toolCall.Parameters);

                    var toolInput = new ToolInput
                    {
                        ToolName = toolCall.ToolName,
                        Parameters = toolCall.Parameters,
                        ExecutionId = executionId
                    };

                    var result = await tool.ExecuteAsync(toolInput, cancellationToken);
                    toolResults.Add(result);

                    // Log tool call result
                    _toolCallLogger.LogToolResult(executionId, toolCall.ToolName, result.Success, result.Data, result.Error, DateTime.UtcNow);

                    // Add tool result to session history
                    _sessionHistory.AddToolResult(executionId, toolCall.ToolName, result.Success, result.Data, result.Error);
                }
            }

            // Update context after tool calls
            if (toolResults.Any())
            {
                await ((DatabaseAgentContextManager)_contextManager).UpdateContextAfterToolCallsAsync(executionId, toolResults);
            }

            // Check if all tool calls were successful
            var allSuccessful = toolResults.All(r => r.Success);
            var anySuccessful = toolResults.Any(r => r.Success);

            if (allSuccessful)
            {
                Status = AgentStatus.Completed;
            }
            else if (anySuccessful)
            {
                Status = AgentStatus.Completed; // Partial success, but some operations completed
            }
            else
            {
                Status = AgentStatus.Error;
            }

            // Build response message from tool results only
            // The LLM only outputs tool calls, so we don't need to handle text content
            var responseMessage = BuildResponseMessage(toolResults);

            // Add the agent's response message to session history so it can see its own responses
            if (!string.IsNullOrEmpty(responseMessage))
            {
                _sessionHistory.AddAssistantMessage(executionId, responseMessage);
            }

            return new AgentResult
            {
                Success = allSuccessful || anySuccessful,
                Message = responseMessage,
                ToolCalls = toolCallResponse.ToolCalls,
                ExecutionId = executionId,
                Context = input.Context
            };
        }
        catch (Exception ex)
        {
            Status = AgentStatus.Error;
            return new AgentResult
            {
                Success = false,
                Error = $"Error processing request: {ex.Message}",
                ExecutionId = input.ExecutionId ?? Guid.NewGuid().ToString()
            };
        }
    }

    public override Task<AgentCapabilities> GetCapabilitiesAsync()
    {
        return Task.FromResult(new AgentCapabilities
        {
            AvailableTools = _tools.Select(t => t.Name).ToList(),
            MaxContextTokens = 128000,
            SupportedLanguages = new[] { "sv", "en" }
        });
    }

    public override Task<IEnumerable<ITool>> GetToolsAsync()
    {
        return Task.FromResult(_tools.AsEnumerable());
    }

    public List<ToolCallLogEntry> GetToolCallLogs(string executionId)
    {
        return _toolCallLogger.GetExecutionLogs(executionId);
    }

    private string BuildResponseMessage(List<ToolResult> toolResults)
    {
        // Build response from tool results only
        // The LLM only outputs tool calls, so we build the response from tool execution results
        var successfulTools = toolResults.Where(r => r.Success).ToList();
        var failedTools = toolResults.Where(r => !r.Success).ToList();

        // Check if there's a SendMessageToUserTool result - this should be the primary response
        var userMessageTool = successfulTools.FirstOrDefault(r => r.ToolName == "send_message_to_user_tool");
        if (userMessageTool != null)
        {
            // If there's a user message tool, use its content as the primary response
            var messageContent = GetUserFriendlyToolSummary(userMessageTool);
            
            // Add other successful operations as additional context
            var otherSuccessfulTools = successfulTools.Where(r => r.ToolName != "send_message_to_user_tool").ToList();
            if (otherSuccessfulTools.Any())
            {
                var additionalInfo = new List<string> { messageContent, "\nYtterligare operationer:" };
                foreach (var result in otherSuccessfulTools)
                {
                    additionalInfo.Add(GetUserFriendlyToolSummary(result));
                }
                messageContent = string.Join("\n", additionalInfo);
            }
            
            // Add failed operations if any
            if (failedTools.Any())
            {
                var errorInfo = new List<string> { messageContent, "\nFöljande operationer misslyckades:" };
                foreach (var result in failedTools)
                {
                    errorInfo.Add($"❌ {result.ToolName}: {result.Error}");
                }
                messageContent = string.Join("\n", errorInfo);
            }
            
            return messageContent;
        }

        // If no user message tool, build response from other tool results
        var response = new List<string>();

        if (successfulTools.Any())
        {
            response.Add("Jag har skapat din gymapp! Här är vad som gjordes:");
            foreach (var result in successfulTools)
            {
                response.Add(GetUserFriendlyToolSummary(result));
            }
        }

        if (failedTools.Any())
        {
            response.Add("\nFöljande operationer misslyckades:");
            foreach (var result in failedTools)
            {
                response.Add($"❌ {result.ToolName}: {result.Error}");
            }
        }

        return string.Join("\n", response);
    }

    private string GetUserFriendlyToolSummary(ToolResult result)
    {
        if (result.Data == null)
            return "✅ Operation slutförd";

        try
        {
            // Parse the tool result data to create user-friendly messages
            var dataJson = JsonSerializer.Serialize(result.Data);
            var dataDict = JsonSerializer.Deserialize<Dictionary<string, object>>(dataJson);

            return result.ToolName switch
            {
                "create_application_with_groups_tool" => GetCreateApplicationSummary(dataDict ?? new Dictionary<string, object>()),
                "add_content_to_group_tool" => GetAddContentSummary(dataDict ?? new Dictionary<string, object>()),
                "add_group_to_application_tool" => GetAddGroupSummary(dataDict ?? new Dictionary<string, object>()),
                "add_attributes_to_class_tool" => GetAddAttributesSummary(dataDict ?? new Dictionary<string, object>()),
                "add_relations_to_class_tool" => GetAddRelationsSummary(dataDict ?? new Dictionary<string, object>()),
                "add_clusters_to_class_tool" => GetAddClustersSummary(dataDict ?? new Dictionary<string, object>()),
                "send_message_to_user_tool" => GetUserMessageSummary(dataDict ?? new Dictionary<string, object>()),
                _ => "✅ Operation slutförd"
            };
        }
        catch
        {
            return "✅ Operation slutförd";
        }
    }

    private string GetCreateApplicationSummary(Dictionary<string, object> data)
    {
        if (data.TryGetValue("app_name", out var appName) && 
            data.TryGetValue("groups_created", out var groupsCount) &&
            data.TryGetValue("group_names", out var groupNames))
        {
            var groupNamesList = JsonSerializer.Deserialize<List<string>>(groupNames.ToString() ?? "[]") ?? new List<string>();
            var groupsText = string.Join(", ", groupNamesList);
            return $"✅ Skapade appen '{appName}' med {groupsCount} grupper: {groupsText}";
        }
        return "✅ Skapade appen";
    }

    private string GetAddContentSummary(Dictionary<string, object> data)
    {
        if (data.TryGetValue("group_name", out var groupName) && 
            data.TryGetValue("classes_added", out var classesCount))
        {
            return $"✅ Lade till {classesCount} klasser i gruppen '{groupName}'";
        }
        return "✅ Lade till innehåll i grupp";
    }

    private string GetAddGroupSummary(Dictionary<string, object> data)
    {
        if (data.TryGetValue("group_name", out var groupName))
        {
            return $"✅ Lade till gruppen '{groupName}' till appen";
        }
        return "✅ Lade till grupp till app";
    }

    private string GetAddAttributesSummary(Dictionary<string, object> data)
    {
        if (data.TryGetValue("class_name", out var className) && 
            data.TryGetValue("attributes_added", out var attributesCount))
        {
            return $"✅ Lade till {attributesCount} attribut till klassen '{className}'";
        }
        return "✅ Lade till attribut till klass";
    }

    private string GetAddRelationsSummary(Dictionary<string, object> data)
    {
        if (data.TryGetValue("class_name", out var className) && 
            data.TryGetValue("relations_added", out var relationsCount))
        {
            return $"✅ Lade till {relationsCount} relationer till klassen '{className}'";
        }
        return "✅ Lade till relationer till klass";
    }

    private string GetAddClustersSummary(Dictionary<string, object> data)
    {
        if (data.TryGetValue("class_name", out var className) && 
            data.TryGetValue("clusters_added", out var clustersCount))
        {
            return $"✅ Lade till {clustersCount} kluster till klassen '{className}'";
        }
        return "✅ Lade till kluster till klass";
    }

    private string GetUserMessageSummary(Dictionary<string, object> data)
    {
        if (data.TryGetValue("message", out var message))
        {
            // Return the actual message content from SendMessageToUserTool
            return message.ToString() ?? "💬 Meddelande skickat";
        }
        return "💬 Meddelande skickat";
    }

    private string GetToolResultSummary(ToolResult result)
    {
        if (result.Data == null)
            return "Slutförd";

        try
        {
            var data = JsonSerializer.Serialize(result.Data, new JsonSerializerOptions { WriteIndented = false });
            if (data.Length > 100)
            {
                data = data.Substring(0, 97) + "...";
            }
            return data;
        }
        catch
        {
            return "Slutförd";
        }
    }
}
