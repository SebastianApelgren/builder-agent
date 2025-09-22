using System.Text.Json.Serialization;

namespace RequirementsAgent.Models;

// Main requirements file structure
public class RequirementsFile
{
    [JsonPropertyName("overall_description")]
    public string OverallDescription { get; set; } = string.Empty;

    [JsonPropertyName("areas")]
    public List<Area> Areas { get; set; } = new();
}

// Area structure
public class Area
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = string.Empty;

    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("overview")]
    public string Overview { get; set; } = string.Empty;

    [JsonPropertyName("functional_requirements")]
    public List<FunctionalRequirement> FunctionalRequirements { get; set; } = new();

    [JsonPropertyName("non_functional_requirements")]
    public List<NonFunctionalRequirement> NonFunctionalRequirements { get; set; } = new();
}

// Functional requirement structure
public class FunctionalRequirement
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = string.Empty;

    [JsonPropertyName("title")]
    public string Title { get; set; } = string.Empty;

    [JsonPropertyName("description")]
    public string Description { get; set; } = string.Empty;

    [JsonPropertyName("priority")]
    public string Priority { get; set; } = string.Empty;

    [JsonPropertyName("acceptance_criteria")]
    public List<string> AcceptanceCriteria { get; set; } = new();
}

// Non-functional requirement structure
public class NonFunctionalRequirement
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = string.Empty;

    [JsonPropertyName("title")]
    public string Title { get; set; } = string.Empty;

    [JsonPropertyName("description")]
    public string Description { get; set; } = string.Empty;

    [JsonPropertyName("category")]
    public string Category { get; set; } = string.Empty;

    [JsonPropertyName("metric")]
    public string Metric { get; set; } = string.Empty;

    [JsonPropertyName("priority")]
    public string Priority { get; set; } = string.Empty;
}

// Change log structures
public class ChangeLogFile
{
    [JsonPropertyName("changes")]
    public List<ChangeLog> Changes { get; set; } = new();

    [JsonPropertyName("metadata")]
    public Dictionary<string, object> Metadata { get; set; } = new();
}

public class ChangeLog
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = string.Empty;

    [JsonPropertyName("timestamp")]
    public string Timestamp { get; set; } = string.Empty;

    [JsonPropertyName("action")]
    public string Action { get; set; } = string.Empty;

    [JsonPropertyName("target_type")]
    public string TargetType { get; set; } = string.Empty;

    [JsonPropertyName("target_id")]
    public string TargetId { get; set; } = string.Empty;

    [JsonPropertyName("description")]
    public string Description { get; set; } = string.Empty;

    [JsonPropertyName("reason")]
    public string Reason { get; set; } = string.Empty;

    [JsonPropertyName("changes")]
    public Dictionary<string, object> Changes { get; set; } = new();
}

// Tool input models
public class InitializeRequirementsInput
{
    [JsonPropertyName("overall_description")]
    public string OverallDescription { get; set; } = string.Empty;
}

public class AddAreaWithContentInput
{
    [JsonPropertyName("area_name")]
    public string AreaName { get; set; } = string.Empty;

    [JsonPropertyName("area_overview")]
    public string AreaOverview { get; set; } = string.Empty;

    [JsonPropertyName("functional_requirements")]
    public List<FunctionalRequirementInput>? FunctionalRequirements { get; set; }

    [JsonPropertyName("non_functional_requirements")]
    public List<NonFunctionalRequirementInput>? NonFunctionalRequirements { get; set; }
}

public class AddRequirementToAreaInput
{
    [JsonPropertyName("area_id")]
    public string AreaId { get; set; } = string.Empty;

    [JsonPropertyName("functional_requirements")]
    public List<FunctionalRequirementInput>? FunctionalRequirements { get; set; }

    [JsonPropertyName("non_functional_requirements")]
    public List<NonFunctionalRequirementInput>? NonFunctionalRequirements { get; set; }
}

public class EditRequirementInput
{
    [JsonPropertyName("requirement_id")]
    public string RequirementId { get; set; } = string.Empty;

    [JsonPropertyName("requirement_type")]
    public string RequirementType { get; set; } = string.Empty; // "functional" or "non_functional"

    [JsonPropertyName("changes")]
    public Dictionary<string, object> Changes { get; set; } = new();

    [JsonPropertyName("reason")]
    public string Reason { get; set; } = string.Empty;
}

public class RemoveRequirementInput
{
    [JsonPropertyName("requirement_id")]
    public string RequirementId { get; set; } = string.Empty;

    [JsonPropertyName("requirement_type")]
    public string RequirementType { get; set; } = string.Empty; // "functional" or "non_functional"

    [JsonPropertyName("reason")]
    public string Reason { get; set; } = string.Empty;
}

public class SendMessageToUserInput
{
    [JsonPropertyName("message")]
    public string Message { get; set; } = string.Empty;
}

// Input models for individual requirements
public class FunctionalRequirementInput
{
    [JsonPropertyName("title")]
    public string Title { get; set; } = string.Empty;

    [JsonPropertyName("description")]
    public string Description { get; set; } = string.Empty;

    [JsonPropertyName("priority")]
    public string Priority { get; set; } = string.Empty;

    [JsonPropertyName("acceptance_criteria")]
    public List<string> AcceptanceCriteria { get; set; } = new();
}

public class NonFunctionalRequirementInput
{
    [JsonPropertyName("title")]
    public string Title { get; set; } = string.Empty;

    [JsonPropertyName("description")]
    public string Description { get; set; } = string.Empty;

    [JsonPropertyName("category")]
    public string Category { get; set; } = string.Empty;

    [JsonPropertyName("metric")]
    public string Metric { get; set; } = string.Empty;

    [JsonPropertyName("priority")]
    public string Priority { get; set; } = string.Empty;
}
