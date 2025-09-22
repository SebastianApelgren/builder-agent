using Abstractions.Models;

namespace Abstractions.Interfaces;

public interface IExecutionState
{
    Task<ExecutionState> GetStateAsync(string executionId);
    Task SaveStateAsync(ExecutionState state);
    Task DeleteStateAsync(string executionId);
    Task<bool> StateExistsAsync(string executionId);
}
