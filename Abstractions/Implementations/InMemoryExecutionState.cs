using Abstractions.Interfaces;
using Abstractions.Models;

namespace Abstractions.Implementations;

public class InMemoryExecutionState : IExecutionState
{
    private readonly Dictionary<string, ExecutionState> _states = new();

    public Task<ExecutionState> GetStateAsync(string executionId)
    {
        if (_states.TryGetValue(executionId, out var state))
        {
            return Task.FromResult(state);
        }

        var newState = new ExecutionState
        {
            ExecutionId = executionId,
            Status = AgentStatus.Idle
        };

        _states[executionId] = newState;
        return Task.FromResult(newState);
    }

    public Task SaveStateAsync(ExecutionState state)
    {
        state.LastModified = DateTime.UtcNow;
        _states[state.ExecutionId] = state;
        return Task.CompletedTask;
    }

    public Task DeleteStateAsync(string executionId)
    {
        _states.Remove(executionId);
        return Task.CompletedTask;
    }

    public Task<bool> StateExistsAsync(string executionId)
    {
        return Task.FromResult(_states.ContainsKey(executionId));
    }
}
