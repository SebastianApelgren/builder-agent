using System.Text.Json;
using RequirementsAgent.Models;
using Abstractions.Models;

namespace RequirementsAgent.Services;

public class JsonValidationService
{
    public ValidationResult ValidateToolInput(ToolInput input)
    {
        var errors = new List<ValidationError>();

        if (string.IsNullOrWhiteSpace(input.ToolName))
        {
            errors.Add(new ValidationError("ToolName", "Tool name is required"));
        }

        if (input.Parameters == null)
        {
            errors.Add(new ValidationError("Parameters", "Parameters are required"));
        }

        return new ValidationResult
        {
            IsValid = !errors.Any(),
            Errors = errors
        };
    }

    public T? DeserializeToolInput<T>(string json)
    {
        try
        {
            return JsonSerializer.Deserialize<T>(json, new JsonSerializerOptions
            {
                PropertyNamingPolicy = JsonNamingPolicy.CamelCase
            });
        }
        catch
        {
            return default;
        }
    }

    public bool ValidateRequirementPriority(string priority)
    {
        var validPriorities = new[] { "MUST", "SHOULD", "COULD", "WONT" };
        return validPriorities.Contains(priority);
    }

    public bool ValidateNonFunctionalRequirementCategory(string category)
    {
        var validCategories = new[]
        {
            "Security", "Performance", "Availability", "Scalability", "Usability",
            "Compliance", "Maintainability", "Observability", "Accessibility",
            "Reliability", "Portability", "Localization"
        };
        return validCategories.Contains(category);
    }

    public ValidationResult ValidateFunctionalRequirement(FunctionalRequirementInput requirement)
    {
        var errors = new List<ValidationError>();

        if (string.IsNullOrWhiteSpace(requirement.Title))
        {
            errors.Add(new ValidationError("Title", "Title is required"));
        }

        if (string.IsNullOrWhiteSpace(requirement.Description))
        {
            errors.Add(new ValidationError("Description", "Description is required"));
        }

        if (!ValidateRequirementPriority(requirement.Priority))
        {
            errors.Add(new ValidationError("Priority", "Priority must be MUST, SHOULD, COULD, or WONT"));
        }

        if (requirement.AcceptanceCriteria == null || !requirement.AcceptanceCriteria.Any())
        {
            errors.Add(new ValidationError("AcceptanceCriteria", "At least one acceptance criteria is required"));
        }

        return new ValidationResult
        {
            IsValid = !errors.Any(),
            Errors = errors
        };
    }

    public ValidationResult ValidateNonFunctionalRequirement(NonFunctionalRequirementInput requirement)
    {
        var errors = new List<ValidationError>();

        if (string.IsNullOrWhiteSpace(requirement.Title))
        {
            errors.Add(new ValidationError("Title", "Title is required"));
        }

        if (string.IsNullOrWhiteSpace(requirement.Description))
        {
            errors.Add(new ValidationError("Description", "Description is required"));
        }

        if (!ValidateNonFunctionalRequirementCategory(requirement.Category))
        {
            errors.Add(new ValidationError("Category", "Category must be one of the valid non-functional requirement categories"));
        }

        if (string.IsNullOrWhiteSpace(requirement.Metric))
        {
            errors.Add(new ValidationError("Metric", "Metric is required"));
        }

        if (!ValidateRequirementPriority(requirement.Priority))
        {
            errors.Add(new ValidationError("Priority", "Priority must be MUST, SHOULD, COULD, or WONT"));
        }

        return new ValidationResult
        {
            IsValid = !errors.Any(),
            Errors = errors
        };
    }
}

public class ValidationResult
{
    public bool IsValid { get; set; }
    public List<ValidationError> Errors { get; set; } = new();
}

public class ValidationError
{
    public string Field { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;

    public ValidationError(string field, string message)
    {
        Field = field;
        Message = message;
    }
}
