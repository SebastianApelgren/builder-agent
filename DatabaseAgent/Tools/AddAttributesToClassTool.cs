using Abstractions.Base;
using Abstractions.Models;
using DatabaseAgent.Models;
using DatabaseAgent.Services;
using System.Text.Json;

namespace DatabaseAgent.Tools;

public class AddAttributesToClassTool : BaseTool
{
    private readonly DatabaseFileService _fileService;
    private readonly ChangeLogService _changeLogService;
    private readonly IdGenerationService _idService;
    private readonly JsonValidationService _validationService;

    public AddAttributesToClassTool(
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

    public override string Name => "add_attributes_to_class_tool";
    public override string Description => "Add multiple attributes to a specific class from a JSON string. This allows adding several attributes at once for better efficiency.";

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
                    ["description"] = "Name of the class to add attributes to"
                },
                ["attributes_json"] = new Dictionary<string, object>
                {
                    ["type"] = "string",
                    ["description"] = "JSON string containing an array of attribute structures"
                }
            },
            ["required"] = new[] { "app_name", "group_name", "class_name", "attributes_json" }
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
            var addInput = _validationService.DeserializeToolInput<AddAttributesToClassInput>(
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
            if (!_validationService.IsValidJson(addInput.attributes_json))
            {
                return new ToolResult
                {
                    Success = false,
                    ToolName = Name,
                    Error = "Invalid JSON format in attributes_json",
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

            // Parse attributes data
            var attributesData = JsonSerializer.Deserialize<List<Dictionary<string, object>>>(addInput.attributes_json);
            if (attributesData == null || attributesData.Count == 0)
            {
                return new ToolResult
                {
                    Success = false,
                    ToolName = Name,
                    Error = "No valid attributes were found in the JSON",
                    ExecutionId = input.ExecutionId
                };
            }

            // Ensure attributes array exists
            if (targetClass.attributes == null)
            {
                targetClass.attributes = new List<DBAttribute>();
            }

            // Add each attribute
            var addedAttributes = new List<string>();
            foreach (var attrData in attributesData)
            {
                if (attrData.TryGetValue("name", out var nameObj) && nameObj is JsonElement nameElement)
                {
                    var attrName = nameElement.GetString();
                    if (!string.IsNullOrWhiteSpace(attrName) && attrData.TryGetValue("type", out var typeObj))
                    {
                        // Check if attribute already exists
                        var attrExists = targetClass.attributes.Any(a => a.name.GetLabel("en") == attrName);
                        if (!attrExists)
                        {
                            var attr = CreateAttributeStructure(attrData, appIndex, groupIndex, classIndex, targetClass.attributes.Count);
                            targetClass.attributes.Add(attr);
                            addedAttributes.Add(attrName);
                        }
                    }
                }
            }

            if (addedAttributes.Count == 0)
            {
                return new ToolResult
                {
                    Success = false,
                    ToolName = Name,
                    Error = "No new attributes were added (all already exist or invalid format)",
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
            await _changeLogService.LogAttributesAddedAsync(addInput.app_name, addInput.group_name, addInput.class_name, addedAttributes);

            return new ToolResult
            {
                Success = true,
                ToolName = Name,
                Data = new
                {
                    app_name = addInput.app_name,
                    group_name = addInput.group_name,
                    class_name = addInput.class_name,
                    attributes_added = addedAttributes.Count,
                    attribute_names = addedAttributes,
                    total_attributes = targetClass.attributes.Count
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
                Error = $"Error adding attributes to class: {ex.Message}",
                ExecutionId = input.ExecutionId
            };
        }
    }

    private DBAttribute CreateAttributeStructure(Dictionary<string, object> attrData, int appIndex, int groupIndex, int classIndex, int attrIndex)
    {
        var attr = new DBAttribute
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

        // Set attribute name
        if (attrData.TryGetValue("name", out var nameObj) && nameObj is JsonElement nameElement)
        {
            var attrName = nameElement.GetString();
            if (!string.IsNullOrWhiteSpace(attrName))
            {
                attr.name.SetLabel("en", attrName);
            }
        }

        return attr;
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
