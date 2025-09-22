using Abstractions.Base;
using Abstractions.Models;
using RequirementsAgent.Models;
using RequirementsAgent.Services;
using System.Text.Json;

namespace RequirementsAgent.Tools;

public class InitializeRequirementsTool : BaseTool
{
    private readonly RequirementsFileService _fileService;
    private readonly ChangeLogService _changeLogService;
    private readonly JsonValidationService _validationService;

    public InitializeRequirementsTool(
        RequirementsFileService fileService,
        ChangeLogService changeLogService,
        JsonValidationService validationService)
    {
        _fileService = fileService;
        _changeLogService = changeLogService;
        _validationService = validationService;
    }

    public override string Name => "initialize_requirements_tool";
    public override string Description => "Initialize the requirements document with an overall description of the business application. This creates the foundation for all requirements.";

    public override ToolSchema Schema => new ToolSchema
    {
        Name = Name,
        Description = Description,
        Parameters = new Dictionary<string, object>
        {
            ["type"] = "object",
            ["properties"] = new Dictionary<string, object>
            {
                ["overall_description"] = new Dictionary<string, object>
                {
                    ["type"] = "string",
                    ["description"] = "A comprehensive description of the business application, its purpose, primary users, and value proposition"
                }
            },
            ["required"] = new[] { "overall_description" }
        }
    };

    public override Task<ToolResult> ExecuteAsync(ToolInput input, CancellationToken cancellationToken = default)
    {
        try
        {
            // Validate input
            var validationResult = _validationService.ValidateToolInput(input);
            if (!validationResult.IsValid)
            {
                return Task.FromResult(new ToolResult
                {
                    Success = false,
                    ToolName = Name,
                    Error = $"Invalid input: {string.Join(", ", validationResult.Errors.Select(e => e.Message))}",
                    ExecutionId = input.ExecutionId
                });
            }

            // Deserialize input
            var initInput = _validationService.DeserializeToolInput<InitializeRequirementsInput>(
                JsonSerializer.Serialize(input.Parameters));

            if (initInput == null || string.IsNullOrWhiteSpace(initInput.OverallDescription))
            {
                return Task.FromResult(new ToolResult
                {
                    Success = false,
                    ToolName = Name,
                    Error = "Overall description is required",
                    ExecutionId = input.ExecutionId
                });
            }

            // Load current requirements
            var requirements = _fileService.LoadRequirements();

            // Check if already initialized
            if (!string.IsNullOrWhiteSpace(requirements.OverallDescription))
            {
                return Task.FromResult(new ToolResult
                {
                    Success = false,
                    ToolName = Name,
                    Error = "Requirements document is already initialized. Use edit tools to modify the description.",
                    ExecutionId = input.ExecutionId
                });
            }

            // Initialize requirements
            requirements.OverallDescription = initInput.OverallDescription;
            _fileService.SaveRequirements(requirements);

            // Log the change
            _changeLogService.LogChange(
                "initialize",
                "requirements_document",
                "main",
                "Initialized requirements document with overall description",
                "Agent initialization"
            );

            return Task.FromResult(new ToolResult
            {
                Success = true,
                ToolName = Name,
                Data = new
                {
                    overall_description = requirements.OverallDescription,
                    areas_count = requirements.Areas.Count,
                    message = "Requirements document initialized successfully"
                },
                ExecutionId = input.ExecutionId
            });
        }
        catch (Exception ex)
        {
            return Task.FromResult(new ToolResult
            {
                Success = false,
                ToolName = Name,
                Error = $"Error initializing requirements: {ex.Message}",
                ExecutionId = input.ExecutionId
            });
        }
    }
}
