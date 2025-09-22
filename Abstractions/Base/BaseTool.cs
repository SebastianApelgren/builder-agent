using Abstractions.Interfaces;
using Abstractions.Models;

namespace Abstractions.Base;

public abstract class BaseTool : ITool
{
    public abstract string Name { get; }
    public abstract string Description { get; }
    public abstract ToolSchema Schema { get; }

    public abstract Task<ToolResult> ExecuteAsync(ToolInput input, CancellationToken cancellationToken = default);
}
