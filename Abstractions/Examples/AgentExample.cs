using Abstractions.Base;
using Abstractions.Interfaces;
using Abstractions.Models;

namespace Abstractions.Examples;

// Example of how to implement an agent using the abstractions
public class ExampleAgent : BaseAgent
{
    private readonly List<ITool> _tools;

    public ExampleAgent(
        ILLMProvider llmProvider,
        IContextManager contextManager,
        IExecutionState executionState,
        List<ITool> tools) 
        : base(llmProvider, contextManager, executionState)
    {
        _tools = tools;
    }

    public override string Id => "example-agent";
    public override string Name => "Example Agent";

    public override async Task<AgentResult> ProcessAsync(AgentInput input, CancellationToken cancellationToken = default)
    {
        try
        {
            Status = AgentStatus.Running;

            // Build context window
            var contextWindow = await _contextManager.BuildContextAsync(input.ExecutionId ?? Guid.NewGuid().ToString());

            // Generate tool calls using LLM
            var toolCallRequest = new ToolCallRequest
            {
                SystemPrompt = "You are a helpful assistant.",
                UserMessage = input.Message,
                Context = contextWindow.Items,
                AvailableTools = _tools.Select(t => t.Schema).ToList(),
                UsefulData = input.Context
            };

            var toolCallResponse = await _llmProvider.GenerateToolCallsAsync(toolCallRequest, cancellationToken);

            if (!toolCallResponse.Success)
            {
                return new AgentResult
                {
                    Success = false,
                    Error = toolCallResponse.Error,
                    ExecutionId = input.ExecutionId
                };
            }

            // Execute tool calls
            var toolResults = new List<ToolResult>();
            foreach (var toolCall in toolCallResponse.ToolCalls)
            {
                var tool = _tools.FirstOrDefault(t => t.Name == toolCall.ToolName);
                if (tool != null)
                {
                    var toolInput = new ToolInput
                    {
                        ToolName = toolCall.ToolName,
                        Parameters = toolCall.Parameters,
                        ExecutionId = input.ExecutionId
                    };

                    var result = await tool.ExecuteAsync(toolInput, cancellationToken);
                    toolResults.Add(result);
                }
            }

            Status = AgentStatus.Completed;

            return new AgentResult
            {
                Success = true,
                Message = toolCallResponse.Content,
                ToolCalls = toolCallResponse.ToolCalls,
                ExecutionId = input.ExecutionId
            };
        }
        catch (Exception ex)
        {
            Status = AgentStatus.Error;
            return new AgentResult
            {
                Success = false,
                Error = ex.Message,
                ExecutionId = input.ExecutionId
            };
        }
    }

    public override Task<AgentCapabilities> GetCapabilitiesAsync()
    {
        return Task.FromResult(new AgentCapabilities
        {
            AvailableTools = _tools.Select(t => t.Name).ToList(),
            MaxContextTokens = 4000,
            SupportedLanguages = new[] { "en" }
        });
    }

    public override Task<IEnumerable<ITool>> GetToolsAsync()
    {
        return Task.FromResult(_tools.AsEnumerable());
    }
}
