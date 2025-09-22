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

    public Task AddToContextAsync(string executionId, ContextItem item)
    {
        if (!_contexts.ContainsKey(executionId))
        {
            _contexts[executionId] = new List<ContextItem>();
        }

        _contexts[executionId].Add(item);
        return Task.CompletedTask;
    }

    public Task CompactContextAsync(string executionId, int targetTokens)
    {
        if (!_contexts.ContainsKey(executionId))
            return Task.CompletedTask;

        var items = _contexts[executionId];
        var currentTokens = EstimateTokens(items);

        if (currentTokens <= targetTokens)
            return Task.CompletedTask;

        // Simple compaction: keep the most recent items
        var compactedItems = items
            .OrderByDescending(x => x.Timestamp)
            .TakeWhile((item, index) => EstimateTokens(items.Take(index + 1).ToList()) <= targetTokens)
            .OrderBy(x => x.Timestamp)
            .ToList();

        _contexts[executionId] = compactedItems;
        return Task.CompletedTask;
    }

    public Task ClearContextAsync(string executionId)
    {
        _contexts.Remove(executionId);
        return Task.CompletedTask;
    }

    private static int EstimateTokens(List<ContextItem> items)
    {
        // Simple estimation: ~4 characters per token
        var totalChars = items.Sum(item => item.Content.Length);
        return totalChars / 4;
    }
}
