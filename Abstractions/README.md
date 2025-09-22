# Abstractions

This project contains the core interfaces and base classes for building 12-factor agents.

## Core Components

### Models
- **AgentModels**: Core agent input/output models and status enums
- **ToolModels**: Tool schemas, inputs, and results
- **ContextModels**: Context window management and context items
- **LLMModels**: LLM request/response models
- **ExecutionStateModels**: State management for agent execution

### Interfaces
- **IAgent**: Core agent interface for processing inputs and managing tools
- **ITool**: Tool interface for executing specific functions
- **ILLMProvider**: LLM provider interface for different AI models
- **IContextManager**: Context window management and token estimation
- **IExecutionState**: State persistence and retrieval

### Base Classes
- **BaseAgent**: Abstract base class for implementing agents
- **BaseTool**: Abstract base class for implementing tools

### Implementations
- **InMemoryContextManager**: Simple in-memory context management
- **InMemoryExecutionState**: Simple in-memory state storage

## Key Features

- **Context Window Management**: Easy building of context windows with system prompts, user queries, tool calls, and useful data
- **Tool Integration**: Structured tool calls and results
- **State Management**: Execution state tracking and persistence
- **LLM Flexibility**: Pluggable LLM providers
- **12-Factor Compliance**: Follows the 12-factor agents principles

## Usage Example

```csharp
// Create dependencies
var contextManager = new InMemoryContextManager();
var executionState = new InMemoryExecutionState();
var llmProvider = new YourLLMProvider(); // Implement ILLMProvider
var tools = new List<ITool> { /* your tools */ };

// Create agent
var agent = new YourAgent(llmProvider, contextManager, executionState, tools);

// Process input
var input = new AgentInput { Message = "Hello, world!" };
var result = await agent.ProcessAsync(input);
```

## Next Steps

1. Implement specific LLM providers (OpenAI, etc.)
2. Create individual agent projects
3. Build simple UI for testing
4. Create orchestrator for multi-agent coordination
