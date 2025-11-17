using Abstractions.Interfaces;
using Abstractions.Models;

namespace Abstractions.Implementations;

public class InMemoryContextManager : IContextManager
{
    private readonly Dictionary<string, List<ContextItem>> _contexts = new();

    public Task<ContextWindow> BuildContextAsync(string executionId, int maxTokens = 4000)
    {
        var contextItems = _contexts.GetValueOrDefault(executionId, new List<ContextItem>());
        
        var contextWindow = new ContextWindow
        {
            MaxTokens = maxTokens,
            Items = contextItems.ToList(),
            CurrentTokens = EstimateTokens(contextItems)
        };

        return Task.FromResult(contextWindow);
    }

    private static int EstimateTokens(List<ContextItem> items)
    {
        // Simple estimation: ~4 characters per token
        var totalChars = items.Sum(item => item.Content.Length);
        return totalChars / 4;
    }
}
