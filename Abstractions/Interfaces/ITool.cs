using Abstractions.Models;

namespace Abstractions.Interfaces;

public interface ITool
{
    string Name { get; }
    string Description { get; }
    ToolSchema Schema { get; }
    
    Task<ToolResult> ExecuteAsync(ToolInput input, CancellationToken cancellationToken = default);
}
