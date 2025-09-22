using Abstractions.Models;

namespace Abstractions.Interfaces;

public interface ILLMProvider
{
    string ProviderName { get; }
    
    Task<LLMResponse> GenerateAsync(LLMRequest request, CancellationToken cancellationToken = default);
    Task<ToolCallResponse> GenerateToolCallsAsync(ToolCallRequest request, CancellationToken cancellationToken = default);
    Task<bool> ValidateConfigurationAsync();
}
