using Abstractions.Base;
using Abstractions.Interfaces;
using Abstractions.Models;
using RequirementsAgent.Configuration;
using RequirementsAgent.Services;
using RequirementsAgent.Tools;
using System.Text.Json;

namespace RequirementsAgent;

public class RequirementsAgent : BaseAgent
{
    private readonly List<ITool> _tools;
    private readonly SessionHistoryManager _sessionHistory;
    private readonly ToolCallLoggingService _toolCallLogger;
    private readonly RequirementsAgentContextManager _requirementsContextManager;
    private readonly OpenAIConfig _config;

    public RequirementsAgent(
        ILLMProvider llmProvider,
        IContextManager contextManager,
        IExecutionState executionState,
        WorkspaceService workspaceService,
        RequirementsFileService fileService,
        ChangeLogService changeLogService,
        IdGenerationService idService,
        JsonValidationService validationService,
        SessionHistoryManager sessionHistory,
        ToolCallLoggingService toolCallLogger,
        RequirementsAgentContextManager requirementsContextManager,
        OpenAIConfig config) 
        : base(llmProvider, contextManager, executionState)
    {
        _sessionHistory = sessionHistory;
        _toolCallLogger = toolCallLogger;
        _requirementsContextManager = requirementsContextManager;
        _config = config;
        
        // Initialize tools
        _tools = new List<ITool>
        {
            new InitializeRequirementsTool(fileService, changeLogService, validationService),
            new AddAreaWithContentTool(fileService, changeLogService, idService, validationService),
            new AddRequirementToAreaTool(fileService, changeLogService, idService, validationService),
            new EditRequirementTool(fileService, changeLogService, validationService),
            new RemoveRequirementTool(fileService, changeLogService, validationService),
            new SendMessageToUserTool(validationService)
        };

        // Initialize workspace
        workspaceService.InitializeRequirements();
    }

    public override string Id => "requirements-agent";
    public override string Name => "RequirementsAgent";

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
            ContextWindow contextWindow = await _requirementsContextManager.BuildContextAsync(executionId);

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
                await _requirementsContextManager.UpdateContextAfterToolCallsAsync(executionId, toolResults);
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
                    errorInfo.Add($"[FAIL] {result.ToolName}: {result.Error}");
                }
                messageContent = string.Join("\n", errorInfo);
            }
            
            return messageContent;
        }

        // If no user message tool, build response from other tool results
        var response = new List<string>();

        if (successfulTools.Any())
        {
            response.Add("Jag har arbetat med dina krav! Här är vad som gjordes:");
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
                response.Add($"[FAIL] {result.ToolName}: {result.Error}");
            }
        }

        return string.Join("\n", response);
    }

    private string GetUserFriendlyToolSummary(ToolResult result)
    {
        if (result.Data == null)
            return "[OK] Operation slutförd";

        try
        {
            // Parse the tool result data to create user-friendly messages
            var dataJson = JsonSerializer.Serialize(result.Data);
            var dataDict = JsonSerializer.Deserialize<Dictionary<string, object>>(dataJson);

            return result.ToolName switch
            {
                "initialize_requirements_tool" => GetInitializeRequirementsSummary(dataDict ?? new Dictionary<string, object>()),
                "add_area_with_content_tool" => GetAddAreaWithContentSummary(dataDict ?? new Dictionary<string, object>()),
                "add_requirement_to_area_tool" => GetAddRequirementToAreaSummary(dataDict ?? new Dictionary<string, object>()),
                "edit_requirement_tool" => GetEditRequirementSummary(dataDict ?? new Dictionary<string, object>()),
                "remove_requirement_tool" => GetRemoveRequirementSummary(dataDict ?? new Dictionary<string, object>()),
                "send_message_to_user_tool" => GetUserMessageSummary(dataDict ?? new Dictionary<string, object>()),
                _ => "[OK] Operation slutförd"
            };
        }
        catch
        {
            return "[OK] Operation slutförd";
        }
    }

    private string GetInitializeRequirementsSummary(Dictionary<string, object> data)
    {
        if (data.TryGetValue("message", out var message))
        {
            return $"[OK] {message}";
        }
        return "[OK] Kravdokument initialiserat";
    }

    private string GetAddAreaWithContentSummary(Dictionary<string, object> data)
    {
        if (data.TryGetValue("area_name", out var areaName) && 
            data.TryGetValue("functional_requirements_added", out var frCount) &&
            data.TryGetValue("non_functional_requirements_added", out var nfrCount))
        {
            return $"[OK] Lade till området '{areaName}' med {frCount} funktionskrav och {nfrCount} icke-funktionskrav";
        }
        return "[OK] Lade till område med innehåll";
    }

    private string GetAddRequirementToAreaSummary(Dictionary<string, object> data)
    {
        if (data.TryGetValue("area_name", out var areaName) && 
            data.TryGetValue("functional_requirements_added", out var frCount) &&
            data.TryGetValue("non_functional_requirements_added", out var nfrCount))
        {
            return $"[OK] Lade till {frCount} funktionskrav och {nfrCount} icke-funktionskrav till området '{areaName}'";
        }
        return "[OK] Lade till krav till område";
    }

    private string GetEditRequirementSummary(Dictionary<string, object> data)
    {
        if (data.TryGetValue("requirement_id", out var reqId) && 
            data.TryGetValue("requirement_type", out var reqType) &&
            data.TryGetValue("reason", out var reason))
        {
            return $"[OK] Redigerade {reqType} krav '{reqId}'. Anledning: {reason}";
        }
        return "[OK] Redigerade krav";
    }

    private string GetRemoveRequirementSummary(Dictionary<string, object> data)
    {
        if (data.TryGetValue("requirement_id", out var reqId) && 
            data.TryGetValue("requirement_title", out var reqTitle) &&
            data.TryGetValue("reason", out var reason))
        {
            return $"[OK] Tog bort krav '{reqTitle}' ({reqId}). Anledning: {reason}";
        }
        return "[OK] Tog bort krav";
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
}
