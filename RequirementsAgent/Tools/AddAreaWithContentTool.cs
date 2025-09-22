using Abstractions.Base;
using Abstractions.Models;
using RequirementsAgent.Models;
using RequirementsAgent.Services;
using System.Text.Json;

namespace RequirementsAgent.Tools;

public class AddAreaWithContentTool : BaseTool
{
    private readonly RequirementsFileService _fileService;
    private readonly ChangeLogService _changeLogService;
    private readonly IdGenerationService _idService;
    private readonly JsonValidationService _validationService;

    public AddAreaWithContentTool(
        RequirementsFileService fileService,
        ChangeLogService changeLogService,
        IdGenerationService idService,
        JsonValidationService validationService)
    {
        _fileService = fileService;
        _changeLogService = changeLogService;
        _idService = idService;
        _validationService = validationService;
    }

    public override string Name => "add_area_with_content_tool";
    public override string Description => "Add a new area to the requirements document with initial functional and non-functional requirements. This creates a new area and populates it with requirements.";

    public override ToolSchema Schema => new ToolSchema
    {
        Name = Name,
        Description = Description,
        Parameters = new Dictionary<string, object>
        {
            ["type"] = "object",
            ["properties"] = new Dictionary<string, object>
            {
                ["area_name"] = new Dictionary<string, object>
                {
                    ["type"] = "string",
                    ["description"] = "Name of the area (e.g., 'User Management', 'Payment Processing')"
                },
                ["area_overview"] = new Dictionary<string, object>
                {
                    ["type"] = "string",
                    ["description"] = "Brief description of the area's responsibility and scope"
                },
                ["functional_requirements"] = new Dictionary<string, object>
                {
                    ["type"] = "array",
                    ["items"] = new Dictionary<string, object>
                    {
                        ["type"] = "object",
                        ["properties"] = new Dictionary<string, object>
                        {
                            ["title"] = new Dictionary<string, object>
                            {
                                ["type"] = "string",
                                ["description"] = "Short title for the requirement"
                            },
                            ["description"] = new Dictionary<string, object>
                            {
                                ["type"] = "string",
                                ["description"] = "Detailed description of what the requirement entails"
                            },
                            ["priority"] = new Dictionary<string, object>
                            {
                                ["type"] = "string",
                                ["enum"] = new[] { "MUST", "SHOULD", "COULD", "WONT" },
                                ["description"] = "Priority level for this requirement"
                            },
                            ["acceptance_criteria"] = new Dictionary<string, object>
                            {
                                ["type"] = "array",
                                ["items"] = new Dictionary<string, object>
                                {
                                    ["type"] = "string"
                                },
                                ["description"] = "List of verifiable criteria for this requirement"
                            }
                        },
                        ["required"] = new[] { "title", "description", "priority", "acceptance_criteria" }
                    },
                    ["description"] = "List of functional requirements for this area (can be empty)"
                },
                ["non_functional_requirements"] = new Dictionary<string, object>
                {
                    ["type"] = "array",
                    ["items"] = new Dictionary<string, object>
                    {
                        ["type"] = "object",
                        ["properties"] = new Dictionary<string, object>
                        {
                            ["title"] = new Dictionary<string, object>
                            {
                                ["type"] = "string",
                                ["description"] = "Short title for the requirement"
                            },
                            ["description"] = new Dictionary<string, object>
                            {
                                ["type"] = "string",
                                ["description"] = "Detailed description of the non-functional requirement"
                            },
                            ["category"] = new Dictionary<string, object>
                            {
                                ["type"] = "string",
                                ["enum"] = new[] { "Security", "Performance", "Availability", "Scalability", "Usability", "Compliance", "Maintainability", "Observability", "Accessibility", "Reliability", "Portability", "Localization" },
                                ["description"] = "Category of the non-functional requirement"
                            },
                            ["metric"] = new Dictionary<string, object>
                            {
                                ["type"] = "string",
                                ["description"] = "Measurable indicator for this requirement"
                            },
                            ["priority"] = new Dictionary<string, object>
                            {
                                ["type"] = "string",
                                ["enum"] = new[] { "MUST", "SHOULD", "COULD", "WONT" },
                                ["description"] = "Priority level for this requirement"
                            }
                        },
                        ["required"] = new[] { "title", "description", "category", "metric", "priority" }
                    },
                    ["description"] = "List of non-functional requirements for this area (can be empty)"
                }
            },
            ["required"] = new[] { "area_name", "area_overview" }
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
            var addInput = _validationService.DeserializeToolInput<AddAreaWithContentInput>(
                JsonSerializer.Serialize(input.Parameters));

            if (addInput == null || string.IsNullOrWhiteSpace(addInput.AreaName) || string.IsNullOrWhiteSpace(addInput.AreaOverview))
            {
                return Task.FromResult(new ToolResult
                {
                    Success = false,
                    ToolName = Name,
                    Error = "Area name and overview are required",
                    ExecutionId = input.ExecutionId
                });
            }

            // Load current requirements
            var requirements = _fileService.LoadRequirements();

            // Check if area with same name already exists
            if (requirements.Areas.Any(a => a.Name.Equals(addInput.AreaName, StringComparison.OrdinalIgnoreCase)))
            {
                return Task.FromResult(new ToolResult
                {
                    Success = false,
                    ToolName = Name,
                    Error = $"Area '{addInput.AreaName}' already exists",
                    ExecutionId = input.ExecutionId
                });
            }

            // Generate area ID
            var areaId = _idService.GenerateAreaId(requirements);

            // Create new area
            var newArea = new Area
            {
                Id = areaId,
                Name = addInput.AreaName,
                Overview = addInput.AreaOverview,
                FunctionalRequirements = new List<FunctionalRequirement>(),
                NonFunctionalRequirements = new List<NonFunctionalRequirement>()
            };

            // Add functional requirements if provided
            var frCount = 0;
            if (addInput.FunctionalRequirements != null)
            {
                foreach (var frInput in addInput.FunctionalRequirements)
                {
                    var frValidation = _validationService.ValidateFunctionalRequirement(frInput);
                    if (!frValidation.IsValid)
                    {
                        return Task.FromResult(new ToolResult
                        {
                            Success = false,
                            ToolName = Name,
                            Error = $"Invalid functional requirement: {string.Join(", ", frValidation.Errors.Select(e => e.Message))}",
                            ExecutionId = input.ExecutionId
                        });
                    }

                    var frId = _idService.GenerateFunctionalRequirementId(requirements);
                    newArea.FunctionalRequirements.Add(new FunctionalRequirement
                    {
                        Id = frId,
                        Title = frInput.Title,
                        Description = frInput.Description,
                        Priority = frInput.Priority,
                        AcceptanceCriteria = frInput.AcceptanceCriteria
                    });
                    frCount++;
                }
            }

            // Add non-functional requirements if provided
            var nfrCount = 0;
            if (addInput.NonFunctionalRequirements != null)
            {
                foreach (var nfrInput in addInput.NonFunctionalRequirements)
                {
                    var nfrValidation = _validationService.ValidateNonFunctionalRequirement(nfrInput);
                    if (!nfrValidation.IsValid)
                    {
                        return Task.FromResult(new ToolResult
                        {
                            Success = false,
                            ToolName = Name,
                            Error = $"Invalid non-functional requirement: {string.Join(", ", nfrValidation.Errors.Select(e => e.Message))}",
                            ExecutionId = input.ExecutionId
                        });
                    }

                    var nfrId = _idService.GenerateNonFunctionalRequirementId(requirements);
                    newArea.NonFunctionalRequirements.Add(new NonFunctionalRequirement
                    {
                        Id = nfrId,
                        Title = nfrInput.Title,
                        Description = nfrInput.Description,
                        Category = nfrInput.Category,
                        Metric = nfrInput.Metric,
                        Priority = nfrInput.Priority
                    });
                    nfrCount++;
                }
            }

            // Add area to requirements
            requirements.Areas.Add(newArea);
            _fileService.SaveRequirements(requirements);

            // Log the change
            _changeLogService.LogChange(
                "add_area_with_content",
                "area",
                areaId,
                $"Added area '{addInput.AreaName}' with {frCount} functional and {nfrCount} non-functional requirements",
                "Agent added new area with requirements"
            );

            return Task.FromResult(new ToolResult
            {
                Success = true,
                ToolName = Name,
                Data = new
                {
                    area_id = areaId,
                    area_name = addInput.AreaName,
                    functional_requirements_added = frCount,
                    non_functional_requirements_added = nfrCount,
                    message = $"Successfully added area '{addInput.AreaName}' with {frCount} functional and {nfrCount} non-functional requirements"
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
                Error = $"Error adding area with content: {ex.Message}",
                ExecutionId = input.ExecutionId
            });
        }
    }
}
