using System.Text.Json;
using RequirementsAgent.Models;

namespace RequirementsAgent.Services;

public class RequirementsFileService
{
    private readonly WorkspaceService _workspaceService;

    public RequirementsFileService(WorkspaceService workspaceService)
    {
        _workspaceService = workspaceService;
    }

    public RequirementsFile LoadRequirements()
    {
        var filePath = _workspaceService.RequirementsFilePath;
        
        if (!File.Exists(filePath))
        {
            return new RequirementsFile
            {
                OverallDescription = "",
                Areas = new List<Area>()
            };
        }

        var json = File.ReadAllText(filePath);
        return JsonSerializer.Deserialize<RequirementsFile>(json, new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        }) ?? new RequirementsFile();
    }

    public void SaveRequirements(RequirementsFile requirements)
    {
        var filePath = _workspaceService.RequirementsFilePath;
        
        var json = JsonSerializer.Serialize(requirements, new JsonSerializerOptions
        {
            WriteIndented = true,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        });

        File.WriteAllText(filePath, json);
    }

    public Area? FindAreaById(string areaId)
    {
        var requirements = LoadRequirements();
        return requirements.Areas.FirstOrDefault(a => a.Id == areaId);
    }

    public FunctionalRequirement? FindFunctionalRequirementById(string requirementId)
    {
        var requirements = LoadRequirements();
        return requirements.Areas
            .SelectMany(a => a.FunctionalRequirements)
            .FirstOrDefault(fr => fr.Id == requirementId);
    }

    public NonFunctionalRequirement? FindNonFunctionalRequirementById(string requirementId)
    {
        var requirements = LoadRequirements();
        return requirements.Areas
            .SelectMany(a => a.NonFunctionalRequirements)
            .FirstOrDefault(nfr => nfr.Id == requirementId);
    }

    public Area? FindAreaContainingRequirement(string requirementId, out string requirementType)
    {
        var requirements = LoadRequirements();
        
        foreach (var area in requirements.Areas)
        {
            if (area.FunctionalRequirements.Any(fr => fr.Id == requirementId))
            {
                requirementType = "functional";
                return area;
            }
            
            if (area.NonFunctionalRequirements.Any(nfr => nfr.Id == requirementId))
            {
                requirementType = "non_functional";
                return area;
            }
        }
        
        requirementType = "";
        return null;
    }
}
