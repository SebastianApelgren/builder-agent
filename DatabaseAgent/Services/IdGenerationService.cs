using System.Security.Cryptography;
using System.Text;

namespace DatabaseAgent.Services;

public class IdGenerationService
{
    public string GenerateJsonPath(int appIndex, int? groupIndex = null, int? classIndex = null, int? attrIndex = null, int? relIndex = null, int? clusterIndex = null)
    {
        var path = "$.applications";
        
        if (appIndex >= 0)
        {
            path += $"[{appIndex}]";
        }

        if (groupIndex.HasValue)
        {
            path += $".db_groups[{groupIndex.Value}]";
        }

        if (classIndex.HasValue)
        {
            path += $".db_classes[{classIndex.Value}]";
        }

        if (attrIndex.HasValue)
        {
            path += $".attributes[{attrIndex.Value}]";
        }

        if (relIndex.HasValue)
        {
            path += $".out_relations[{relIndex.Value}]";
        }

        if (clusterIndex.HasValue)
        {
            path += $".clusters[{clusterIndex.Value}]";
        }

        return path;
    }

    public int GenerateUid()
    {
        // Generate a unique ID similar to your Python implementation
        // Using the first 8 digits of a GUID's integer representation
        var guid = Guid.NewGuid();
        var guidBytes = guid.ToByteArray();
        var guidInt = BitConverter.ToInt64(guidBytes, 0);
        
        // Take the first 8 digits (similar to Python's str(uuid.uuid4().int)[:8])
        var uidString = Math.Abs(guidInt).ToString();
        if (uidString.Length > 8)
        {
            uidString = uidString.Substring(0, 8);
        }
        
        return int.Parse(uidString);
    }

    public string GenerateKey()
    {
        // Generate a unique key string
        return Guid.NewGuid().ToString("N")[..8];
    }

    public string GenerateInRelationId(int appIndex, int groupIndex, int classIndex, int relIndex)
    {
        return GenerateJsonPath(appIndex, groupIndex, classIndex, null, relIndex);
    }
}
