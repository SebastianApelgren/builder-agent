using RequirementsAgent.Models;

namespace RequirementsAgent.Services;

public class IdGenerationService
{
    public string GenerateAreaId(RequirementsFile requirements)
    {
        var existingIds = requirements.Areas.Select(a => a.Id).ToList();
        return GenerateNextId("A", existingIds);
    }

    public string GenerateFunctionalRequirementId(RequirementsFile requirements)
    {
        var existingIds = requirements.Areas
            .SelectMany(a => a.FunctionalRequirements)
            .Select(fr => fr.Id)
            .ToList();
        return GenerateNextId("FR", existingIds);
    }

    public string GenerateNonFunctionalRequirementId(RequirementsFile requirements)
    {
        var existingIds = requirements.Areas
            .SelectMany(a => a.NonFunctionalRequirements)
            .Select(nfr => nfr.Id)
            .ToList();
        return GenerateNextId("NF", existingIds);
    }

    private string GenerateNextId(string prefix, List<string> existingIds)
    {
        var numbers = existingIds
            .Where(id => id.StartsWith(prefix + "-"))
            .Select(id => 
            {
                var numberPart = id.Substring(prefix.Length + 1);
                if (int.TryParse(numberPart, out var number))
                    return number;
                return 0;
            })
            .Where(num => num > 0)
            .ToList();

        var nextNumber = numbers.Any() ? numbers.Max() + 1 : 1;
        return $"{prefix}-{nextNumber:D3}";
    }

    public string GenerateChangeId()
    {
        return Guid.NewGuid().ToString();
    }
}
