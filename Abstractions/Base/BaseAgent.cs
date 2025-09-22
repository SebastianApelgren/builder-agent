using Abstractions.Interfaces;
using Abstractions.Models;

namespace Abstractions.Base;

public abstract class BaseAgent : IAgent
{
    protected readonly ILLMProvider _llmProvider;
    protected readonly IContextManager _contextManager;
    protected readonly IExecutionState _executionState;
    
    protected BaseAgent(
        ILLMProvider llmProvider,
        IContextManager contextManager,
        IExecutionState executionState)
    {
        _llmProvider = llmProvider;
        _contextManager = contextManager;
        _executionState = executionState;
    }

    public abstract string Id { get; }
    public abstract string Name { get; }
    public AgentStatus Status { get; protected set; } = AgentStatus.Idle;

    public abstract Task<AgentResult> ProcessAsync(AgentInput input, CancellationToken cancellationToken = default);
    public abstract Task<AgentCapabilities> GetCapabilitiesAsync();
    public abstract Task<IEnumerable<ITool>> GetToolsAsync();
}
