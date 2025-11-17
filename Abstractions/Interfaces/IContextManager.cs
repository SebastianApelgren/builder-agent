using Abstractions.Models;

namespace Abstractions.Interfaces;

public interface IContextManager
{
    Task<ContextWindow> BuildContextAsync(string executionId, int maxTokens = 128000);
}
