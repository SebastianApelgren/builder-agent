using Abstractions.Models;

namespace Abstractions.Interfaces;

public interface IAgent
{
    string Id { get; }
    string Name { get; }
    AgentStatus Status { get; }
    
    Task<AgentResult> ProcessAsync(AgentInput input, CancellationToken cancellationToken = default);
    Task<AgentCapabilities> GetCapabilitiesAsync();
    Task<IEnumerable<ITool>> GetToolsAsync();
}
