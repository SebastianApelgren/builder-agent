using Abstractions.Base;
using Abstractions.Models;
using RequirementsAgent.Models;
using RequirementsAgent.Services;
using System.Text.Json;

namespace RequirementsAgent.Tools;

public class EditRequirementTool : BaseTool
{
    private readonly RequirementsFileService _fileService;
    private readonly ChangeLogService _changeLogService;
    private readonly JsonValidationService _validationService;

    public EditRequirementTool(
        RequirementsFileService fileService,
        ChangeLogService changeLogService,
        JsonValidationService validationService)
    {
        _fileService = fileService;
        _changeLogService = changeLogService;
        _validationService = validationService;
    }

    public override string Name => "edit_requirement_tool";
    public override string Description => "Edit an existing functional or non-functional requirement. Provide the requirement ID, type, and the fields to change along with a reason for the edit.";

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
                    ["description"] = "ID of the requirement to edit (e.g., 'FR-001' or 'NF-001')"
                },
                ["requirement_type"] = new Dictionary<string, object>
                {
                    ["type"] = "string",
                    ["enum"] = new[] { "functional", "non_functional" },
                    ["description"] = "Type of requirement being edited"
                },
                ["changes"] = new Dictionary<string, object>
                {
                    ["type"] = "object",
                    ["description"] = "Object containing the fields to change and their new values"
                },
                ["reason"] = new Dictionary<string, object>
                {
                    ["type"] = "string",
                    ["description"] = "Reason for editing this requirement"
                }
            },
            ["required"] = new[] { "requirement_id", "requirement_type", "changes", "reason" }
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
            var editInput = _validationService.DeserializeToolInput<EditRequirementInput>(
                JsonSerializer.Serialize(input.Parameters));

            if (editInput == null || string.IsNullOrWhiteSpace(editInput.RequirementId) || 
                string.IsNullOrWhiteSpace(editInput.RequirementType) || 
                string.IsNullOrWhiteSpace(editInput.Reason) ||
                editInput.Changes == null || !editInput.Changes.Any())
            {
                return Task.FromResult(new ToolResult
                {
                    Success = false,
                    ToolName = Name,
                    Error = "Requirement ID, type, changes, and reason are required",
                    ExecutionId = input.ExecutionId
                });
            }

            // Load current requirements
            var requirements = _fileService.LoadRequirements();

            // Find the area containing this requirement
            var area = _fileService.FindAreaContainingRequirement(editInput.RequirementId, out var actualRequirementType);
            if (area == null)
            {
                return Task.FromResult(new ToolResult
                {
                    Success = false,
                    ToolName = Name,
                    Error = $"Requirement with ID '{editInput.RequirementId}' not found",
                    ExecutionId = input.ExecutionId
                });
            }

            // Validate that the requirement type matches
            if (actualRequirementType != editInput.RequirementType)
            {
                return Task.FromResult(new ToolResult
                {
                    Success = false,
                    ToolName = Name,
                    Error = $"Requirement type mismatch. Expected '{actualRequirementType}' but got '{editInput.RequirementType}'",
                    ExecutionId = input.ExecutionId
                });
            }

            var changesMade = new Dictionary<string, object>();
            var oldValues = new Dictionary<string, object>();

            // Edit functional requirement
            if (editInput.RequirementType == "functional")
            {
                var requirement = area.FunctionalRequirements.FirstOrDefault(fr => fr.Id == editInput.RequirementId);
                if (requirement == null)
                {
                    return Task.FromResult(new ToolResult
                    {
                        Success = false,
                        ToolName = Name,
                        Error = $"Functional requirement with ID '{editInput.RequirementId}' not found",
                        ExecutionId = input.ExecutionId
                    });
                }

                // Apply changes
                foreach (var change in editInput.Changes)
                {
                    var oldValue = change.Key switch
                    {
                        "title" => requirement.Title,
                        "description" => requirement.Description,
                        "priority" => requirement.Priority,
                        "acceptance_criteria" => JsonSerializer.Serialize(requirement.AcceptanceCriteria),
                        _ => null
                    };

                    if (oldValue != null)
                    {
                        oldValues[change.Key] = oldValue;

                        switch (change.Key)
                        {
                            case "title":
                                if (change.Value is string title)
                                {
                                    requirement.Title = title;
                                    changesMade["title"] = title;
                                }
                                break;
                            case "description":
                                if (change.Value is string description)
                                {
                                    requirement.Description = description;
                                    changesMade["description"] = description;
                                }
                                break;
                            case "priority":
                                if (change.Value is string priority && _validationService.ValidateRequirementPriority(priority))
                                {
                                    requirement.Priority = priority;
                                    changesMade["priority"] = priority;
                                }
                                else
                                {
                                    return Task.FromResult(new ToolResult
                                    {
                                        Success = false,
                                        ToolName = Name,
                                        Error = "Invalid priority value. Must be MUST, SHOULD, COULD, or WONT",
                                        ExecutionId = input.ExecutionId
                                    });
                                }
                                break;
                            case "acceptance_criteria":
                                if (change.Value is JsonElement criteriaElement)
                                {
                                    var criteria = JsonSerializer.Deserialize<List<string>>(criteriaElement.GetRawText());
                                    if (criteria != null && criteria.Any())
                                    {
                                        requirement.AcceptanceCriteria = criteria;
                                        changesMade["acceptance_criteria"] = criteria;
                                    }
                                }
                                break;
                        }
                    }
                }
            }
            // Edit non-functional requirement
            else if (editInput.RequirementType == "non_functional")
            {
                var requirement = area.NonFunctionalRequirements.FirstOrDefault(nfr => nfr.Id == editInput.RequirementId);
                if (requirement == null)
                {
                    return Task.FromResult(new ToolResult
                    {
                        Success = false,
                        ToolName = Name,
                        Error = $"Non-functional requirement with ID '{editInput.RequirementId}' not found",
                        ExecutionId = input.ExecutionId
                    });
                }

                // Apply changes
                foreach (var change in editInput.Changes)
                {
                    var oldValue = change.Key switch
                    {
                        "title" => requirement.Title,
                        "description" => requirement.Description,
                        "category" => requirement.Category,
                        "metric" => requirement.Metric,
                        "priority" => requirement.Priority,
                        _ => null
                    };

                    if (oldValue != null)
                    {
                        oldValues[change.Key] = oldValue;

                        switch (change.Key)
                        {
                            case "title":
                                if (change.Value is string title)
                                {
                                    requirement.Title = title;
                                    changesMade["title"] = title;
                                }
                                break;
                            case "description":
                                if (change.Value is string description)
                                {
                                    requirement.Description = description;
                                    changesMade["description"] = description;
                                }
                                break;
                            case "category":
                                if (change.Value is string category && _validationService.ValidateNonFunctionalRequirementCategory(category))
                                {
                                    requirement.Category = category;
                                    changesMade["category"] = category;
                                }
                                else
                                {
                                    return Task.FromResult(new ToolResult
                                    {
                                        Success = false,
                                        ToolName = Name,
                                        Error = "Invalid category value",
                                        ExecutionId = input.ExecutionId
                                    });
                                }
                                break;
                            case "metric":
                                if (change.Value is string metric)
                                {
                                    requirement.Metric = metric;
                                    changesMade["metric"] = metric;
                                }
                                break;
                            case "priority":
                                if (change.Value is string priority && _validationService.ValidateRequirementPriority(priority))
                                {
                                    requirement.Priority = priority;
                                    changesMade["priority"] = priority;
                                }
                                else
                                {
                                    return Task.FromResult(new ToolResult
                                    {
                                        Success = false,
                                        ToolName = Name,
                                        Error = "Invalid priority value. Must be MUST, SHOULD, COULD, or WONT",
                                        ExecutionId = input.ExecutionId
                                    });
                                }
                                break;
                        }
                    }
                }
            }

            if (!changesMade.Any())
            {
                return Task.FromResult(new ToolResult
                {
                    Success = false,
                    ToolName = Name,
                    Error = "No valid changes were made to the requirement",
                    ExecutionId = input.ExecutionId
                });
            }

            // Save requirements
            _fileService.SaveRequirements(requirements);

            // Log the change
            _changeLogService.LogChange(
                "edit_requirement",
                editInput.RequirementType,
                editInput.RequirementId,
                $"Edited {editInput.RequirementType} requirement '{editInput.RequirementId}' in area '{area.Name}'",
                editInput.Reason,
                new Dictionary<string, object>
                {
                    ["changes_made"] = changesMade,
                    ["old_values"] = oldValues
                }
            );

            return Task.FromResult(new ToolResult
            {
                Success = true,
                ToolName = Name,
                Data = new
                {
                    requirement_id = editInput.RequirementId,
                    requirement_type = editInput.RequirementType,
                    area_name = area.Name,
                    changes_made = changesMade.Keys.ToList(),
                    reason = editInput.Reason,
                    message = $"Successfully edited {editInput.RequirementType} requirement '{editInput.RequirementId}'"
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
                Error = $"Error editing requirement: {ex.Message}",
                ExecutionId = input.ExecutionId
            });
        }
    }
}
