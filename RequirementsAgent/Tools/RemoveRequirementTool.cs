using Abstractions.Base;
using Abstractions.Models;
using RequirementsAgent.Models;
using RequirementsAgent.Services;
using System.Text.Json;

namespace RequirementsAgent.Tools;

public class RemoveRequirementTool : BaseTool
{
    private readonly RequirementsFileService _fileService;
    private readonly ChangeLogService _changeLogService;
    private readonly JsonValidationService _validationService;

    public RemoveRequirementTool(
        RequirementsFileService fileService,
        ChangeLogService changeLogService,
        JsonValidationService validationService)
    {
        _fileService = fileService;
        _changeLogService = changeLogService;
        _validationService = validationService;
    }

    public override string Name => "remove_requirement_tool";
    public override string Description => "Remove a functional or non-functional requirement from the requirements document. Provide the requirement ID, type, and reason for removal.";

    public override ToolSchema Schema => new ToolSchema
    {
        Name = Name,
        Description = Description,
        Parameters = new Dictionary<string, object>
        {
            ["type"] = "object",
            ["properties"] = new Dictionary<string, object>
            {
                ["requirement_id"] = new Dictionary<string, object>
                {
                    ["type"] = "string",
                    ["description"] = "ID of the requirement to remove (e.g., 'FR-001' or 'NF-001')"
                },
                ["requirement_type"] = new Dictionary<string, object>
                {
                    ["type"] = "string",
                    ["enum"] = new[] { "functional", "non_functional" },
                    ["description"] = "Type of requirement being removed"
                },
                ["reason"] = new Dictionary<string, object>
                {
                    ["type"] = "string",
                    ["description"] = "Reason for removing this requirement"
                }
            },
            ["required"] = new[] { "requirement_id", "requirement_type", "reason" }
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
            var removeInput = _validationService.DeserializeToolInput<RemoveRequirementInput>(
                JsonSerializer.Serialize(input.Parameters));

            if (removeInput == null || string.IsNullOrWhiteSpace(removeInput.RequirementId) || 
                string.IsNullOrWhiteSpace(removeInput.RequirementType) || 
                string.IsNullOrWhiteSpace(removeInput.Reason))
            {
                return Task.FromResult(new ToolResult
                {
                    Success = false,
                    ToolName = Name,
                    Error = "Requirement ID, type, and reason are required",
                    ExecutionId = input.ExecutionId
                });
            }

            // Load current requirements
            var requirements = _fileService.LoadRequirements();

            // Find the area containing this requirement
            var area = _fileService.FindAreaContainingRequirement(removeInput.RequirementId, out var actualRequirementType);
            if (area == null)
            {
                return Task.FromResult(new ToolResult
                {
                    Success = false,
                    ToolName = Name,
                    Error = $"Requirement with ID '{removeInput.RequirementId}' not found",
                    ExecutionId = input.ExecutionId
                });
            }

            // Validate that the requirement type matches
            if (actualRequirementType != removeInput.RequirementType)
            {
                return Task.FromResult(new ToolResult
                {
                    Success = false,
                    ToolName = Name,
                    Error = $"Requirement type mismatch. Expected '{actualRequirementType}' but got '{removeInput.RequirementType}'",
                    ExecutionId = input.ExecutionId
                });
            }

            string requirementTitle = "";
            var removedRequirement = new Dictionary<string, object>();

            // Remove functional requirement
            if (removeInput.RequirementType == "functional")
            {
                var requirement = area.FunctionalRequirements.FirstOrDefault(fr => fr.Id == removeInput.RequirementId);
                if (requirement == null)
                {
                    return Task.FromResult(new ToolResult
                    {
                        Success = false,
                        ToolName = Name,
                        Error = $"Functional requirement with ID '{removeInput.RequirementId}' not found",
                        ExecutionId = input.ExecutionId
                    });
                }

                requirementTitle = requirement.Title;
                removedRequirement = new Dictionary<string, object>
                {
                    ["id"] = requirement.Id,
                    ["title"] = requirement.Title,
                    ["description"] = requirement.Description,
                    ["priority"] = requirement.Priority,
                    ["acceptance_criteria"] = requirement.AcceptanceCriteria
                };

                area.FunctionalRequirements.Remove(requirement);
            }
            // Remove non-functional requirement
            else if (removeInput.RequirementType == "non_functional")
            {
                var requirement = area.NonFunctionalRequirements.FirstOrDefault(nfr => nfr.Id == removeInput.RequirementId);
                if (requirement == null)
                {
                    return Task.FromResult(new ToolResult
                    {
                        Success = false,
                        ToolName = Name,
                        Error = $"Non-functional requirement with ID '{removeInput.RequirementId}' not found",
                        ExecutionId = input.ExecutionId
                    });
                }

                requirementTitle = requirement.Title;
                removedRequirement = new Dictionary<string, object>
                {
                    ["id"] = requirement.Id,
                    ["title"] = requirement.Title,
                    ["description"] = requirement.Description,
                    ["category"] = requirement.Category,
                    ["metric"] = requirement.Metric,
                    ["priority"] = requirement.Priority
                };

                area.NonFunctionalRequirements.Remove(requirement);
            }

            // Save requirements
            _fileService.SaveRequirements(requirements);

            // Log the change
            _changeLogService.LogChange(
                "remove_requirement",
                removeInput.RequirementType,
                removeInput.RequirementId,
                $"Removed {removeInput.RequirementType} requirement '{requirementTitle}' from area '{area.Name}'",
                removeInput.Reason,
                new Dictionary<string, object>
                {
                    ["removed_requirement"] = removedRequirement
                }
            );

            return Task.FromResult(new ToolResult
            {
                Success = true,
                ToolName = Name,
                Data = new
                {
                    requirement_id = removeInput.RequirementId,
                    requirement_type = removeInput.RequirementType,
                    requirement_title = requirementTitle,
                    area_name = area.Name,
                    reason = removeInput.Reason,
                    message = $"Successfully removed {removeInput.RequirementType} requirement '{requirementTitle}' from area '{area.Name}'"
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
                Error = $"Error removing requirement: {ex.Message}",
                ExecutionId = input.ExecutionId
            });
        }
    }
}
