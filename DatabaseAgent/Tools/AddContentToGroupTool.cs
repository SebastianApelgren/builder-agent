using Abstractions.Base;
using Abstractions.Models;
using DatabaseAgent.Models;
using DatabaseAgent.Services;
using System.Text.Json;

namespace DatabaseAgent.Tools;

public class AddContentToGroupTool : BaseTool
{
    private readonly DatabaseFileService _fileService;
    private readonly ChangeLogService _changeLogService;
    private readonly IdGenerationService _idService;
    private readonly JsonValidationService _validationService;

    public AddContentToGroupTool(
        DatabaseFileService fileService,
        ChangeLogService changeLogService,
        IdGenerationService idService,
        JsonValidationService validationService)
    {
        _fileService = fileService;
        _changeLogService = changeLogService;
        _idService = idService;
        _validationService = validationService;
    }

    public override string Name => "add_content_to_group_tool";
    public override string Description => "Add complete content (classes, attributes, relations, clusters) to an existing group. This allows populating a group that was created empty.";

    public override ToolSchema Schema => new ToolSchema
    {
        Name = Name,
        Description = Description,
        Parameters = new Dictionary<string, object>
        {
            ["type"] = "object",
            ["properties"] = new Dictionary<string, object>
            {
                ["app_name"] = new Dictionary<string, object>
                {
                    ["type"] = "string",
                    ["description"] = "Name of the application"
                },
                ["group_name"] = new Dictionary<string, object>
                {
                    ["type"] = "string",
                    ["description"] = "Name of the group to populate"
                },
                ["classes_json"] = new Dictionary<string, object>
                {
                    ["type"] = "string",
                    ["description"] = "JSON string containing an array of class structures with full content"
                }
            },
            ["required"] = new[] { "app_name", "group_name", "classes_json" }
        }
    };

    public override async Task<ToolResult> ExecuteAsync(ToolInput input, CancellationToken cancellationToken = default)
    {
        try
        {
            // Validate input
            var validationResult = _validationService.ValidateToolInput(input);
            if (!validationResult.IsValid)
            {
                return new ToolResult
                {
                    Success = false,
                    ToolName = Name,
                    Error = $"Invalid input: {string.Join(", ", validationResult.Errors.Select(e => e.Message))}",
                    ExecutionId = input.ExecutionId
                };
            }

            // Deserialize input
            var addInput = _validationService.DeserializeToolInput<AddContentToGroupInput>(
                JsonSerializer.Serialize(input.Parameters));

            if (addInput == null)
            {
                return new ToolResult
                {
                    Success = false,
                    ToolName = Name,
                    Error = "Failed to deserialize input parameters",
                    ExecutionId = input.ExecutionId
                };
            }

            // Validate required fields
            if (string.IsNullOrWhiteSpace(addInput.app_name) || string.IsNullOrWhiteSpace(addInput.group_name))
            {
                return new ToolResult
                {
                    Success = false,
                    ToolName = Name,
                    Error = "Application name and group name are required",
                    ExecutionId = input.ExecutionId
                };
            }

            // Parse and validate the JSON
            if (!_validationService.IsValidJson(addInput.classes_json))
            {
                return new ToolResult
                {
                    Success = false,
                    ToolName = Name,
                    Error = "Invalid JSON format in classes_json",
                    ExecutionId = input.ExecutionId
                };
            }

            // Load current database
            var database = await _fileService.LoadDatabaseAsync();

            // Find the application and group
            Application? targetApp = null;
            DBGroup? targetGroup = null;
            int appIndex = -1;
            int groupIndex = -1;

            for (int i = 0; i < database.applications.Count; i++)
            {
                var app = database.applications[i];
                if (app.name.GetLabel("en") == addInput.app_name)
                {
                    targetApp = app;
                    appIndex = i;
                    for (int j = 0; j < app.db_groups.Count; j++)
                    {
                        var group = app.db_groups[j];
                        if (group.name.GetLabel("en") == addInput.group_name)
                        {
                            targetGroup = group;
                            groupIndex = j;
                            break;
                        }
                    }
                    break;
                }
            }

            if (targetApp == null)
            {
                return new ToolResult
                {
                    Success = false,
                    ToolName = Name,
                    Error = $"Application '{addInput.app_name}' not found",
                    ExecutionId = input.ExecutionId
                };
            }

            if (targetGroup == null)
            {
                return new ToolResult
                {
                    Success = false,
                    ToolName = Name,
                    Error = $"Group '{addInput.group_name}' not found in application '{addInput.app_name}'",
                    ExecutionId = input.ExecutionId
                };
            }

            // Parse classes data
            var classesData = JsonSerializer.Deserialize<List<Dictionary<string, object>>>(addInput.classes_json);
            if (classesData == null || classesData.Count == 0)
            {
                return new ToolResult
                {
                    Success = false,
                    ToolName = Name,
                    Error = "No valid classes were found in the JSON",
                    ExecutionId = input.ExecutionId
                };
            }

            // Clear existing classes (since we're replacing content)
            targetGroup.db_classes.Clear();

            // Add each class with full content
            var addedClasses = new List<string>();
            for (int i = 0; i < classesData.Count; i++)
            {
                var classData = classesData[i];
                if (classData.TryGetValue("name", out var nameObj) && nameObj is JsonElement nameElement)
                {
                    var className = nameElement.GetString();
                    if (!string.IsNullOrWhiteSpace(className))
                    {
                        var dbClass = CreateClassStructure(classData, appIndex, groupIndex, i);
                        targetGroup.db_classes.Add(dbClass);
                        addedClasses.Add(className);
                    }
                }
            }

            if (addedClasses.Count == 0)
            {
                return new ToolResult
                {
                    Success = false,
                    ToolName = Name,
                    Error = "No valid classes were found in the JSON",
                    ExecutionId = input.ExecutionId
                };
            }

            // Validate database before saving
            var dbValidation = _validationService.ValidateDatabase(database);
            if (!dbValidation.IsValid)
            {
                return new ToolResult
                {
                    Success = false,
                    ToolName = Name,
                    Error = $"Database validation failed: {string.Join(", ", dbValidation.Errors.Select(e => e.Message))}",
                    ExecutionId = input.ExecutionId
                };
            }

            // Save changes
            await _fileService.SaveDatabaseAsync(database);

            // Calculate totals for logging
            var totalAttributes = targetGroup.db_classes.Sum(c => c.attributes.Count);
            var totalRelations = targetGroup.db_classes.Sum(c => c.out_relations.Count + c.in_relations.Count);
            var totalClusters = targetGroup.db_classes.Sum(c => c.clusters.Count);

            // Log the change
            await _changeLogService.LogContentAddedToGroupAsync(addInput.app_name, addInput.group_name, addedClasses, 
                totalAttributes, totalRelations, totalClusters);

            return new ToolResult
            {
                Success = true,
                ToolName = Name,
                Data = new
                {
                    app_name = addInput.app_name,
                    group_name = addInput.group_name,
                    classes_added = addedClasses.Count,
                    class_names = addedClasses,
                    total_attributes = totalAttributes,
                    total_relations = totalRelations,
                    total_clusters = totalClusters
                },
                ExecutionId = input.ExecutionId
            };
        }
        catch (Exception ex)
        {
            return new ToolResult
            {
                Success = false,
                ToolName = Name,
                Error = $"Error adding content to group: {ex.Message}",
                ExecutionId = input.ExecutionId
            };
        }
    }

    private DBClass CreateClassStructure(Dictionary<string, object> classData, int appIndex, int groupIndex, int classIndex)
    {
        var dbClass = new DBClass
        {
            _id = _idService.GenerateJsonPath(appIndex, groupIndex, classIndex),
            _cmd = "created",
            uid = _idService.GenerateUid(),
            key = _idService.GenerateKey(),
            name = new LocalizedLabel(),
            description = GetStringValue(classData, "description"),
            _primary_key = "uid",
            own_segment = GetBoolValue(classData, "own_segment"),
            own_cluster = GetBoolValue(classData, "own_cluster"),
            attributes = new List<DBAttribute>(),
            out_relations = new List<object>(),
            in_relations = new List<object>(),
            clusters = new List<DBCluster>()
        };

        // Set class name
        if (classData.TryGetValue("name", out var nameObj) && nameObj is JsonElement nameElement)
        {
            var className = nameElement.GetString();
            if (!string.IsNullOrWhiteSpace(className))
            {
                dbClass.name.SetLabel("en", className);
            }
        }

        // Process attributes if they exist
        if (classData.TryGetValue("attributes", out var attrsObj) && attrsObj is JsonElement attrsElement)
        {
            if (attrsElement.ValueKind == JsonValueKind.Array)
            {
                var attributes = JsonSerializer.Deserialize<List<Dictionary<string, object>>>(attrsElement.GetRawText());
                if (attributes != null)
                {
                    for (int i = 0; i < attributes.Count; i++)
                    {
                        var attrData = attributes[i];
                        if (attrData.TryGetValue("name", out var attrNameObj) && attrNameObj is JsonElement attrNameElement)
                        {
                            var attrName = attrNameElement.GetString();
                            if (!string.IsNullOrWhiteSpace(attrName) && attrData.TryGetValue("type", out var typeObj))
                            {
                                var attr = CreateAttributeStructure(attrData, appIndex, groupIndex, classIndex, i);
                                dbClass.attributes.Add(attr);
                            }
                        }
                    }
                }
            }
        }

        // Process relations if they exist
        if (classData.TryGetValue("out_relations", out var relsObj) && relsObj is JsonElement relsElement)
        {
            if (relsElement.ValueKind == JsonValueKind.Array)
            {
                var relations = JsonSerializer.Deserialize<List<Dictionary<string, object>>>(relsElement.GetRawText());
                if (relations != null)
                {
                    for (int i = 0; i < relations.Count; i++)
                    {
                        var relData = relations[i];
                        if (relData.TryGetValue("out_name", out var relNameObj) && relNameObj is JsonElement relNameElement)
                        {
                            var relName = relNameElement.GetString();
                            if (!string.IsNullOrWhiteSpace(relName))
                            {
                                var rel = CreateRelationStructure(relData, appIndex, groupIndex, classIndex, i);
                                dbClass.out_relations.Add(rel);

                                // Automatically create corresponding in relation with only _id
                                var inRel = new Dictionary<string, object>
                                {
                                    ["_id"] = _idService.GenerateInRelationId(appIndex, groupIndex, classIndex, i)
                                };
                                dbClass.in_relations.Add(inRel);
                            }
                        }
                    }
                }
            }
        }

        // Process clusters if they exist
        if (classData.TryGetValue("clusters", out var clustersObj) && clustersObj is JsonElement clustersElement)
        {
            if (clustersElement.ValueKind == JsonValueKind.Array)
            {
                var clusters = JsonSerializer.Deserialize<List<Dictionary<string, object>>>(clustersElement.GetRawText());
                if (clusters != null)
                {
                    for (int i = 0; i < clusters.Count; i++)
                    {
                        var clusterData = clusters[i];
                        if (clusterData.TryGetValue("name", out var clusterNameObj) && clusterNameObj is JsonElement clusterNameElement)
                        {
                            var clusterName = clusterNameElement.GetString();
                            if (!string.IsNullOrWhiteSpace(clusterName))
                            {
                                var cluster = CreateClusterStructure(clusterData, appIndex, groupIndex, classIndex, i);
                                dbClass.clusters.Add(cluster);
                            }
                        }
                    }
                }
            }
        }

        return dbClass;
    }

    private DBAttribute CreateAttributeStructure(Dictionary<string, object> attrData, int appIndex, int groupIndex, int classIndex, int attrIndex)
    {
        return new DBAttribute
        {
            _id = _idService.GenerateJsonPath(appIndex, groupIndex, classIndex, attrIndex),
            _cmd = "created",
            uid = _idService.GenerateUid(),
            key = _idService.GenerateKey(),
            type = GetIntValue(attrData, "type"),
            name = new LocalizedLabel(),
            _primary_key = "uid",
            cluster = GetStringValue(attrData, "cluster"),
            is_name = GetBoolValue(attrData, "is_name"),
            is_primary_key = GetBoolValue(attrData, "is_primary_key"),
            default_string = GetStringValue(attrData, "default_string"),
            default_bool = GetBoolValue(attrData, "default_bool"),
            default_long = GetLongValue(attrData, "default_long"),
            default_double = GetDoubleValue(attrData, "default_double"),
            numeric_length = GetIntValue(attrData, "numeric_length"),
            numeric_decimals = GetIntValue(attrData, "numeric_decimals"),
            size = GetIntValue(attrData, "size")
        };
    }

    private DBRelation CreateRelationStructure(Dictionary<string, object> relData, int appIndex, int groupIndex, int classIndex, int relIndex)
    {
        return new DBRelation
        {
            _id = _idService.GenerateJsonPath(appIndex, groupIndex, classIndex, null, relIndex),
            _cmd = "created",
            uid = _idService.GenerateUid(),
            key = _idService.GenerateKey(),
            out_name = GetStringValue(relData, "out_name"),
            in_name = GetStringValue(relData, "in_name", $"in{GetStringValue(relData, "out_name")}"),
            _primary_key = "uid",
            out_cardinality = GetIntValue(relData, "out_cardinality", 1),
            in_cardinality = GetIntValue(relData, "in_cardinality", 0),
            out_can_create_by = GetBoolValue(relData, "out_can_create_by"),
            out_is_component = GetBoolValue(relData, "out_is_component"),
            in_is_parent = GetBoolValue(relData, "in_is_parent"),
            out_description = GetStringValue(relData, "out_description"),
            in_description = GetStringValue(relData, "in_description", $"Incoming relation for {GetStringValue(relData, "out_description")}"),
            out_class = GetStringValue(relData, "out_class"),
            out_cluster = GetStringValue(relData, "out_cluster"),
            in_class = GetStringValue(relData, "in_class"),
            in_cluster = GetStringValue(relData, "in_cluster")
        };
    }

    private DBCluster CreateClusterStructure(Dictionary<string, object> clusterData, int appIndex, int groupIndex, int classIndex, int clusterIndex)
    {
        return new DBCluster
        {
            _id = _idService.GenerateJsonPath(appIndex, groupIndex, classIndex, null, null, clusterIndex),
            _cmd = "created",
            uid = _idService.GenerateUid(),
            key = _idService.GenerateKey(),
            name = new LocalizedLabel(),
            description = GetStringValue(clusterData, "description"),
            _primary_key = "uid",
            attributes = new List<string>(),
            out_relations = new List<string>(),
            in_relations = new List<string>()
        };
    }

    private string GetStringValue(Dictionary<string, object> data, string key, string defaultValue = "")
    {
        if (data.TryGetValue(key, out var value) && value is JsonElement element)
        {
            return element.GetString() ?? defaultValue;
        }
        return defaultValue;
    }

    private int GetIntValue(Dictionary<string, object> data, string key, int defaultValue = 0)
    {
        if (data.TryGetValue(key, out var value) && value is JsonElement element)
        {
            return element.GetInt32();
        }
        return defaultValue;
    }

    private bool GetBoolValue(Dictionary<string, object> data, string key, bool defaultValue = false)
    {
        if (data.TryGetValue(key, out var value) && value is JsonElement element)
        {
            return element.GetBoolean();
        }
        return defaultValue;
    }

    private long? GetLongValue(Dictionary<string, object> data, string key)
    {
        if (data.TryGetValue(key, out var value) && value is JsonElement element)
        {
            return element.GetInt64();
        }
        return null;
    }

    private double? GetDoubleValue(Dictionary<string, object> data, string key)
    {
        if (data.TryGetValue(key, out var value) && value is JsonElement element)
        {
            return element.GetDouble();
        }
        return null;
    }
}
