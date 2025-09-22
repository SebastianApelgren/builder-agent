using Abstractions.Base;
using Abstractions.Models;
using RequirementsAgent.Models;
using RequirementsAgent.Services;
using System.Text.Json;

namespace RequirementsAgent.Tools;

public class AddRequirementToAreaTool : BaseTool
{
    private readonly RequirementsFileService _fileService;
    private readonly ChangeLogService _changeLogService;
    private readonly IdGenerationService _idService;
    private readonly JsonValidationService _validationService;

    public AddRequirementToAreaTool(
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

    public override string Name => "add_requirement_to_area_tool";
    public override string Description => "Add functional and/or non-functional requirements to an existing area. You can add one or both types of requirements in a single call.";

    public override ToolSchema Schema => new ToolSchema
    {
        Name = Name,
        Description = Description,
        Parameters = new Dictionary<string, object>
        {
            ["type"] = "object",
            ["properties"] = new Dictionary<string, object>
            {
                ["area_id"] = new Dictionary<string, object>
                {
                    ["type"] = "string",
                    ["description"] = "ID of the area to add requirements to (e.g., 'A-001')"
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
                    ["description"] = "List of functional requirements to add (can be empty or null)"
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
                    ["description"] = "List of non-functional requirements to add (can be empty or null)"
                }
            },
            ["required"] = new[] { "area_id" }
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
            var addInput = _validationService.DeserializeToolInput<AddRequirementToAreaInput>(
                JsonSerializer.Serialize(input.Parameters));

            if (addInput == null || string.IsNullOrWhiteSpace(addInput.AreaId))
            {
                return Task.FromResult(new ToolResult
                {
                    Success = false,
                    ToolName = Name,
                    Error = "Area ID is required",
                    ExecutionId = input.ExecutionId
                });
            }

            // Check if at least one type of requirement is provided
            if ((addInput.FunctionalRequirements == null || !addInput.FunctionalRequirements.Any()) &&
                (addInput.NonFunctionalRequirements == null || !addInput.NonFunctionalRequirements.Any()))
            {
                return Task.FromResult(new ToolResult
                {
                    Success = false,
                    ToolName = Name,
                    Error = "At least one functional or non-functional requirement must be provided",
                    ExecutionId = input.ExecutionId
                });
            }

            // Load current requirements
            var requirements = _fileService.LoadRequirements();

            // Find the area
            var area = requirements.Areas.FirstOrDefault(a => a.Id == addInput.AreaId);
            if (area == null)
            {
                return Task.FromResult(new ToolResult
                {
                    Success = false,
                    ToolName = Name,
                    Error = $"Area with ID '{addInput.AreaId}' not found",
                    ExecutionId = input.ExecutionId
                });
            }

            var addedRequirementIds = new List<string>();
            var frCount = 0;
            var nfrCount = 0;

            // Add functional requirements if provided
            if (addInput.FunctionalRequirements != null && addInput.FunctionalRequirements.Any())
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
                    area.FunctionalRequirements.Add(new FunctionalRequirement
                    {
                        Id = frId,
                        Title = frInput.Title,
                        Description = frInput.Description,
                        Priority = frInput.Priority,
                        AcceptanceCriteria = frInput.AcceptanceCriteria
                    });
                    addedRequirementIds.Add(frId);
                    frCount++;

                    // Log individual functional requirement
                    _changeLogService.LogChange(
                        "add_requirement",
                        "functional_requirement",
                        frId,
                        $"Added functional requirement '{frInput.Title}' to area '{area.Name}'",
                        "Agent added functional requirement"
                    );
                }
            }

            // Add non-functional requirements if provided
            if (addInput.NonFunctionalRequirements != null && addInput.NonFunctionalRequirements.Any())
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
                    area.NonFunctionalRequirements.Add(new NonFunctionalRequirement
                    {
                        Id = nfrId,
                        Title = nfrInput.Title,
                        Description = nfrInput.Description,
                        Category = nfrInput.Category,
                        Metric = nfrInput.Metric,
                        Priority = nfrInput.Priority
                    });
                    addedRequirementIds.Add(nfrId);
                    nfrCount++;

                    // Log individual non-functional requirement
                    _changeLogService.LogChange(
                        "add_requirement",
                        "non_functional_requirement",
                        nfrId,
                        $"Added non-functional requirement '{nfrInput.Title}' to area '{area.Name}'",
                        "Agent added non-functional requirement"
                    );
                }
            }

            // Save requirements
            _fileService.SaveRequirements(requirements);

            // Log the overall operation
            _changeLogService.LogChange(
                "add_requirements_to_area",
                "area",
                addInput.AreaId,
                $"Added {frCount} functional and {nfrCount} non-functional requirements to area '{area.Name}'",
                "Agent added multiple requirements to area"
            );

            return Task.FromResult(new ToolResult
            {
                Success = true,
                ToolName = Name,
                Data = new
                {
                    area_id = addInput.AreaId,
                    area_name = area.Name,
                    functional_requirements_added = frCount,
                    non_functional_requirements_added = nfrCount,
                    added_requirement_ids = addedRequirementIds,
                    message = $"Successfully added {frCount} functional and {nfrCount} non-functional requirements to area '{area.Name}'"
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
                Error = $"Error adding requirements to area: {ex.Message}",
                ExecutionId = input.ExecutionId
            });
        }
    }
}
