using Abstractions.Base;
using Abstractions.Models;
using DatabaseAgent.Models;
using DatabaseAgent.Services;
using System.Text.Json;

namespace DatabaseAgent.Tools;

public class AddRelationsToClassTool : BaseTool
{
    private readonly DatabaseFileService _fileService;
    private readonly ChangeLogService _changeLogService;
    private readonly IdGenerationService _idService;
    private readonly JsonValidationService _validationService;

    public AddRelationsToClassTool(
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

    public override string Name => "add_relations_to_class_tool";
    public override string Description => "Add multiple out relations to a specific class from a JSON string. In relations are automatically generated for each out relation created. This allows adding several relations at once for better efficiency.";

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
                    ["description"] = "Name of the group"
                },
                ["class_name"] = new Dictionary<string, object>
                {
                    ["type"] = "string",
                    ["description"] = "Name of the class to add relations to"
                },
                ["relations_json"] = new Dictionary<string, object>
                {
                    ["type"] = "string",
                    ["description"] = "JSON string containing an array of out relation structures"
                }
            },
            ["required"] = new[] { "app_name", "group_name", "class_name", "relations_json" }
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
            var addInput = _validationService.DeserializeToolInput<AddRelationsToClassInput>(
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
            if (string.IsNullOrWhiteSpace(addInput.app_name) || 
                string.IsNullOrWhiteSpace(addInput.group_name) || 
                string.IsNullOrWhiteSpace(addInput.class_name))
            {
                return new ToolResult
                {
                    Success = false,
                    ToolName = Name,
                    Error = "Application name, group name, and class name are required",
                    ExecutionId = input.ExecutionId
                };
            }

            // Parse and validate the JSON
            if (!_validationService.IsValidJson(addInput.relations_json))
            {
                return new ToolResult
                {
                    Success = false,
                    ToolName = Name,
                    Error = "Invalid JSON format in relations_json",
                    ExecutionId = input.ExecutionId
                };
            }

            // Load current database
            var database = await _fileService.LoadDatabaseAsync();

            // Find the application, group, and class
            Application? targetApp = null;
            DBGroup? targetGroup = null;
            DBClass? targetClass = null;
            int appIndex = -1;
            int groupIndex = -1;
            int classIndex = -1;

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
                            for (int k = 0; k < group.db_classes.Count; k++)
                            {
                                var cls = group.db_classes[k];
                                if (cls.name.GetLabel("en") == addInput.class_name)
                                {
                                    targetClass = cls;
                                    classIndex = k;
                                    break;
                                }
                            }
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

            if (targetClass == null)
            {
                return new ToolResult
                {
                    Success = false,
                    ToolName = Name,
                    Error = $"Class '{addInput.class_name}' not found in group '{addInput.group_name}'",
                    ExecutionId = input.ExecutionId
                };
            }

            // Parse relations data
            var relationsData = JsonSerializer.Deserialize<List<Dictionary<string, object>>>(addInput.relations_json);
            if (relationsData == null || relationsData.Count == 0)
            {
                return new ToolResult
                {
                    Success = false,
                    ToolName = Name,
                    Error = "No valid relations were found in the JSON",
                    ExecutionId = input.ExecutionId
                };
            }

            // Ensure relations arrays exist
            if (targetClass.out_relations == null)
            {
                targetClass.out_relations = new List<object>();
            }
            if (targetClass.in_relations == null)
            {
                targetClass.in_relations = new List<object>();
            }

            // Add each relation
            var addedOutRelations = new List<string>();
            var addedInRelations = new List<string>();

            foreach (var relationData in relationsData)
            {
                if (relationData.TryGetValue("out_name", out var relNameObj) && relNameObj is JsonElement relNameElement)
                {
                    var relName = relNameElement.GetString();
                    if (!string.IsNullOrWhiteSpace(relName))
                    {
                        // Check if relation already exists
                        var relationExists = targetClass.out_relations.Any(r => 
                            r is Dictionary<string, object> dict && 
                            dict.TryGetValue("out_name", out var existingName) && 
                            existingName.ToString() == relName);

                        if (!relationExists)
                        {
                            var relation = CreateRelationStructure(relationData, appIndex, groupIndex, classIndex, targetClass.out_relations.Count);
                            targetClass.out_relations.Add(relation);
                            addedOutRelations.Add(relName);

                            // Automatically create corresponding in relation with only _id
                            var inRel = new Dictionary<string, object>
                            {
                                ["_id"] = _idService.GenerateInRelationId(appIndex, groupIndex, classIndex, targetClass.in_relations.Count)
                            };
                            targetClass.in_relations.Add(inRel);
                            addedInRelations.Add($"auto_generated_for_{relName}");
                        }
                    }
                }
            }

            var totalAdded = addedOutRelations.Count + addedInRelations.Count;
            if (totalAdded == 0)
            {
                return new ToolResult
                {
                    Success = false,
                    ToolName = Name,
                    Error = "No new relations were added (all already exist or invalid format)",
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

            // Log the change
            await _changeLogService.LogRelationsAddedAsync(addInput.app_name, addInput.group_name, addInput.class_name, 
                addedOutRelations, addedInRelations);

            return new ToolResult
            {
                Success = true,
                ToolName = Name,
                Data = new
                {
                    app_name = addInput.app_name,
                    group_name = addInput.group_name,
                    class_name = addInput.class_name,
                    out_relations_added = addedOutRelations.Count,
                    in_relations_added = addedInRelations.Count,
                    total_relations_added = totalAdded,
                    out_relation_names = addedOutRelations,
                    total_out_relations = targetClass.out_relations.Count,
                    total_in_relations = targetClass.in_relations.Count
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
                Error = $"Error adding relations to class: {ex.Message}",
                ExecutionId = input.ExecutionId
            };
        }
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
}
