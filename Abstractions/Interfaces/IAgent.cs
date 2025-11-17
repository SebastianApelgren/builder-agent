using Abstractions.Models;

namespace Abstractions.Interfaces;

public interface IAgent
{
    AgentStatus Status { get; }
    
    Task<AgentResult> ProcessAsync(AgentInput input, CancellationToken cancellationToken = default);
    Task<IEnumerable<ITool>> GetToolsAsync();
}
