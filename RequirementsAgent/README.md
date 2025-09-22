# Requirements Agent

A specialized AI agent that analyzes business applications and creates comprehensive functional and non-functional requirements documents.

## Features

- **Intelligent Analysis**: Analyzes business descriptions and extracts structured requirements
- **Comprehensive Logging**: All agent actions are logged with detailed change tracking
- **Tool-Based Architecture**: Uses specialized tools for different operations
- **JSON Schema Compliance**: Requirements follow a structured JSON schema
- **Workspace Isolation**: Each agent run gets its own timestamped workspace

## Architecture

The Requirements Agent follows the same pattern as the Database Agent and implements the Abstractions framework:

### Tools

1. **InitializeRequirementsTool** - Creates the initial requirements document structure
2. **AddAreaWithContentTool** - Creates new areas with initial functional and non-functional requirements
3. **AddRequirementToAreaTool** - Adds requirements to existing areas (supports both FR and NFR)
4. **EditRequirementTool** - Modifies existing requirements with reason tracking
5. **RemoveRequirementTool** - Removes requirements with justification
6. **SendMessageToUserTool** - Handles user communication

### Services

- **WorkspaceService** - Manages timestamped workspaces
- **RequirementsFileService** - Handles requirements.json file operations
- **ChangeLogService** - Tracks all changes with detailed logging
- **IdGenerationService** - Generates unique IDs (A-001, FR-001, NF-001, etc.)
- **JsonValidationService** - Validates input and requirements structure
- **SessionHistoryManager** - Manages conversation history
- **ToolCallLoggingService** - Logs all tool executions
- **RequirementsAgentContextManager** - Builds context for the LLM

## Requirements Structure

The agent creates requirements following this JSON schema:

```json
{
  "overall_description": "Business application description",
  "areas": [
    {
      "id": "A-001",
      "name": "Area Name",
      "overview": "Area description",
      "functional_requirements": [
        {
          "id": "FR-001",
          "title": "Requirement Title",
          "description": "Detailed description",
          "priority": "MUST|SHOULD|COULD|WONT",
          "acceptance_criteria": ["Criteria 1", "Criteria 2"]
        }
      ],
      "non_functional_requirements": [
        {
          "id": "NF-001",
          "title": "Requirement Title",
          "description": "Detailed description",
          "category": "Security|Performance|Availability|...",
          "metric": "Measurable indicator",
          "priority": "MUST|SHOULD|COULD|WONT"
        }
      ]
    }
  ]
}
```

## Logging and Change Tracking

Every action performed by the agent is logged in detail:

- **Change Logs**: Stored in `requirements.changes` with timestamps, actions, and reasons
- **Tool Call Logs**: Track execution time and success/failure of each tool
- **Session History**: Maintains conversation context for the LLM
- **Reason Tracking**: Edit and remove operations require justification

## Usage

1. **Setup**: Configure OpenAI API key in `appsettings.json`
2. **Run**: Execute the RequirementsAgent project
3. **Input**: Describe your business application or idea
4. **Output**: The agent will create structured requirements documents

### Example Usage

```
You: I want to build an e-commerce platform for selling books

Agent: I'll analyze your business idea and create comprehensive requirements...
[Agent calls tools to initialize, create areas, and add requirements]
```

## Configuration

Update `appsettings.json`:

```json
{
  "OpenAI": {
    "ApiKey": "your-openai-api-key-here",
    "Model": "gpt-4",
    "MaxTokens": 4000,
    "Temperature": 0.7
  }
}
```

## Workspace Structure

Each agent run creates a timestamped workspace:

```
AgentWorkspaces/
└── RequirementsAgent_20250121_143022/
    ├── requirements.json          # Main requirements document
    └── requirements.changes       # Change log with all modifications
```

## Agent Intelligence

The agent demonstrates intelligence in:

- **Priority Assignment**: Analyzes business value to assign MUST/SHOULD/COULD/WONT priorities
- **Category Suggestions**: Suggests appropriate non-functional requirement categories
- **Requirement Analysis**: Breaks down business ideas into structured requirements
- **Justification**: Always provides reasons for edits and removals

## Integration

The Requirements Agent can be integrated into multi-agent systems:

- Implements the Abstractions framework interfaces
- Can be orchestrated by other agents
- Provides structured output for downstream processing
- Maintains comprehensive audit trails

## Development

Built with:
- .NET 8.0
- Abstractions framework
- OpenAI GPT-4 integration
- JSON schema validation
- Comprehensive logging and change tracking
