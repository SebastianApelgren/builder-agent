using Abstractions.Models;

namespace Abstractions.Interfaces;

public interface IContextManager
{
    Task<ContextWindow> BuildContextAsync(string executionId, int maxTokens = 4000);
    Task AddToContextAsync(string executionId, ContextItem item);
    Task CompactContextAsync(string executionId, int targetTokens);
    Task ClearContextAsync(string executionId);
}
