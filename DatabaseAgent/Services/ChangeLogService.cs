using DatabaseAgent.Models;

namespace DatabaseAgent.Services;

public class ChangeLogService
{
    private readonly DatabaseFileService _fileService;

    public ChangeLogService(DatabaseFileService fileService)
    {
        _fileService = fileService;
    }

    public async Task<ChangeLog> CreateChangeLogAsync(string changeType, string details, Dictionary<string, object>? metadata = null)
    {
        var changeLog = new ChangeLog
        {
            change_type = changeType,
            details = details,
            metadata = metadata ?? new Dictionary<string, object>(),
            operations = new List<ChangeOperation>()
        };

        await _fileService.AddChangeLogAsync(changeLog);
        return changeLog;
    }

    public ChangeOperation CreateOperation(string operationType, string targetType, string targetId, string targetName, 
        Dictionary<string, object>? oldValues = null, Dictionary<string, object>? newValues = null, string? description = null)
    {
        return new ChangeOperation
        {
            operation_type = operationType,
            target_type = targetType,
            target_id = targetId,
            target_name = targetName,
            old_values = oldValues ?? new Dictionary<string, object>(),
            new_values = newValues ?? new Dictionary<string, object>(),
            description = description ?? $"{operationType} {targetType} '{targetName}'"
        };
    }

    public async Task LogApplicationCreatedAsync(string appName, List<string> groupNames)
    {
        var metadata = new Dictionary<string, object>
        {
            ["app_name"] = appName,
            ["groups_count"] = groupNames.Count,
            ["group_names"] = groupNames
        };

        var operations = new List<ChangeOperation>
        {
            CreateOperation("create", "application", appName, appName, 
                description: $"Created application '{appName}'")
        };

        foreach (var groupName in groupNames)
        {
            operations.Add(CreateOperation("create", "group", groupName, groupName,
                description: $"Created group '{groupName}' in application '{appName}'"));
        }

        var changeLog = new ChangeLog
        {
            change_type = "application_with_groups_created",
            details = $"Created application '{appName}' with {groupNames.Count} empty groups: {string.Join(", ", groupNames)}",
            metadata = metadata,
            operations = operations
        };

        await _fileService.AddChangeLogAsync(changeLog);
    }

    public async Task LogContentAddedToGroupAsync(string appName, string groupName, List<string> classNames, 
        int totalAttributes, int totalRelations, int totalClusters)
    {
        var metadata = new Dictionary<string, object>
        {
            ["app_name"] = appName,
            ["group_name"] = groupName,
            ["classes_added"] = classNames,
            ["total_classes"] = classNames.Count,
            ["total_attributes"] = totalAttributes,
            ["total_relations"] = totalRelations,
            ["total_clusters"] = totalClusters
        };

        var operations = new List<ChangeOperation>();
        foreach (var className in classNames)
        {
            operations.Add(CreateOperation("create", "class", className, className,
                description: $"Created class '{className}' in group '{groupName}'"));
        }

        var changeLog = new ChangeLog
        {
            change_type = "content_added_to_group",
            details = $"Added {classNames.Count} classes with full content to group '{groupName}': {string.Join(", ", classNames)}",
            metadata = metadata,
            operations = operations
        };

        await _fileService.AddChangeLogAsync(changeLog);
    }

    public async Task LogGroupAddedAsync(string appName, string groupName)
    {
        var metadata = new Dictionary<string, object>
        {
            ["app_name"] = appName,
            ["group_name"] = groupName
        };

        var operations = new List<ChangeOperation>
        {
            CreateOperation("create", "group", groupName, groupName,
                description: $"Added group '{groupName}' to application '{appName}'")
        };

        var changeLog = new ChangeLog
        {
            change_type = "group_added_to_application",
            details = $"Added new group '{groupName}' to application '{appName}'",
            metadata = metadata,
            operations = operations
        };

        await _fileService.AddChangeLogAsync(changeLog);
    }

    public async Task LogAttributesAddedAsync(string appName, string groupName, string className, List<string> attributeNames)
    {
        var metadata = new Dictionary<string, object>
        {
            ["app_name"] = appName,
            ["group_name"] = groupName,
            ["class_name"] = className,
            ["attributes_added"] = attributeNames,
            ["total_attributes"] = attributeNames.Count
        };

        var operations = new List<ChangeOperation>();
        foreach (var attrName in attributeNames)
        {
            operations.Add(CreateOperation("create", "attribute", attrName, attrName,
                description: $"Added attribute '{attrName}' to class '{className}'"));
        }

        var changeLog = new ChangeLog
        {
            change_type = "attributes_added_to_class",
            details = $"Added {attributeNames.Count} attributes to class '{className}': {string.Join(", ", attributeNames)}",
            metadata = metadata,
            operations = operations
        };

        await _fileService.AddChangeLogAsync(changeLog);
    }

    public async Task LogRelationsAddedAsync(string appName, string groupName, string className, 
        List<string> outRelationNames, List<string> inRelationNames)
    {
        var metadata = new Dictionary<string, object>
        {
            ["app_name"] = appName,
            ["group_name"] = groupName,
            ["class_name"] = className,
            ["out_relations_added"] = outRelationNames,
            ["in_relations_added"] = inRelationNames,
            ["total_out_relations"] = outRelationNames.Count,
            ["total_in_relations"] = inRelationNames.Count
        };

        var operations = new List<ChangeOperation>();
        foreach (var relName in outRelationNames)
        {
            operations.Add(CreateOperation("create", "relation", relName, relName,
                description: $"Added out relation '{relName}' to class '{className}'"));
        }
        foreach (var relName in inRelationNames)
        {
            operations.Add(CreateOperation("create", "relation", relName, relName,
                description: $"Added in relation '{relName}' to class '{className}'"));
        }

        var changeLog = new ChangeLog
        {
            change_type = "relations_added_to_class",
            details = $"Added {outRelationNames.Count + inRelationNames.Count} relations to class '{className}': {outRelationNames.Count} out, {inRelationNames.Count} in",
            metadata = metadata,
            operations = operations
        };

        await _fileService.AddChangeLogAsync(changeLog);
    }

    public async Task LogClustersAddedAsync(string appName, string groupName, string className, List<string> clusterNames)
    {
        var metadata = new Dictionary<string, object>
        {
            ["app_name"] = appName,
            ["group_name"] = groupName,
            ["class_name"] = className,
            ["clusters_added"] = clusterNames,
            ["total_clusters"] = clusterNames.Count
        };

        var operations = new List<ChangeOperation>();
        foreach (var clusterName in clusterNames)
        {
            operations.Add(CreateOperation("create", "cluster", clusterName, clusterName,
                description: $"Added cluster '{clusterName}' to class '{className}'"));
        }

        var changeLog = new ChangeLog
        {
            change_type = "clusters_added_to_class",
            details = $"Added {clusterNames.Count} clusters to class '{className}': {string.Join(", ", clusterNames)}",
            metadata = metadata,
            operations = operations
        };

        await _fileService.AddChangeLogAsync(changeLog);
    }
}
