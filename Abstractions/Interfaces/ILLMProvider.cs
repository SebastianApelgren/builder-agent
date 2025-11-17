using Abstractions.Models;

namespace Abstractions.Interfaces;

public interface ILLMProvider
{
    string Name { get; }
    
    Task<ToolCallResponse> GenerateToolCallsAsync(ToolCallRequest request, CancellationToken cancellationToken = default);
}
