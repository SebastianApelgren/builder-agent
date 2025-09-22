using Abstractions.Base;
using Abstractions.Models;
using DatabaseAgent.Models;
using DatabaseAgent.Services;
using System.Text.Json;

namespace DatabaseAgent.Tools;

public class AddClustersToClassTool : BaseTool
{
    private readonly DatabaseFileService _fileService;
    private readonly ChangeLogService _changeLogService;
    private readonly IdGenerationService _idService;
    private readonly JsonValidationService _validationService;

    public AddClustersToClassTool(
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

    public override string Name => "add_clusters_to_class_tool";
    public override string Description => "Add multiple clusters to a specific class from a JSON string. This allows adding several clusters at once for better efficiency.";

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
                    ["description"] = "Name of the class to add clusters to"
                },
                ["clusters_json"] = new Dictionary<string, object>
                {
                    ["type"] = "string",
                    ["description"] = "JSON string containing an array of cluster structures"
                }
            },
            ["required"] = new[] { "app_name", "group_name", "class_name", "clusters_json" }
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
            var addInput = _validationService.DeserializeToolInput<AddClustersToClassInput>(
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
            if (!_validationService.IsValidJson(addInput.clusters_json))
            {
                return new ToolResult
                {
                    Success = false,
                    ToolName = Name,
                    Error = "Invalid JSON format in clusters_json",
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

            // Parse clusters data
            var clustersData = JsonSerializer.Deserialize<List<Dictionary<string, object>>>(addInput.clusters_json);
            if (clustersData == null || clustersData.Count == 0)
            {
                return new ToolResult
                {
                    Success = false,
                    ToolName = Name,
                    Error = "No valid clusters were found in the JSON",
                    ExecutionId = input.ExecutionId
                };
            }

            // Ensure clusters array exists
            if (targetClass.clusters == null)
            {
                targetClass.clusters = new List<DBCluster>();
            }

            // Add each cluster
            var addedClusters = new List<string>();
            foreach (var clusterData in clustersData)
            {
                if (clusterData.TryGetValue("name", out var nameObj) && nameObj is JsonElement nameElement)
                {
                    var clusterName = nameElement.GetString();
                    if (!string.IsNullOrWhiteSpace(clusterName))
                    {
                        // Check if cluster already exists
                        var clusterExists = targetClass.clusters.Any(c => c.name.GetLabel("en") == clusterName);
                        if (!clusterExists)
                        {
                            var cluster = CreateClusterStructure(clusterData, appIndex, groupIndex, classIndex, targetClass.clusters.Count);
                            targetClass.clusters.Add(cluster);
                            addedClusters.Add(clusterName);
                        }
                    }
                }
            }

            if (addedClusters.Count == 0)
            {
                return new ToolResult
                {
                    Success = false,
                    ToolName = Name,
                    Error = "No new clusters were added (all already exist or invalid format)",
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
            await _changeLogService.LogClustersAddedAsync(addInput.app_name, addInput.group_name, addInput.class_name, addedClusters);

            return new ToolResult
            {
                Success = true,
                ToolName = Name,
                Data = new
                {
                    app_name = addInput.app_name,
                    group_name = addInput.group_name,
                    class_name = addInput.class_name,
                    clusters_added = addedClusters.Count,
                    cluster_names = addedClusters,
                    total_clusters = targetClass.clusters.Count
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
                Error = $"Error adding clusters to class: {ex.Message}",
                ExecutionId = input.ExecutionId
            };
        }
    }

    private DBCluster CreateClusterStructure(Dictionary<string, object> clusterData, int appIndex, int groupIndex, int classIndex, int clusterIndex)
    {
        var cluster = new DBCluster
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

        // Set cluster name
        if (clusterData.TryGetValue("name", out var nameObj) && nameObj is JsonElement nameElement)
        {
            var clusterName = nameElement.GetString();
            if (!string.IsNullOrWhiteSpace(clusterName))
            {
                cluster.name.SetLabel("en", clusterName);
            }
        }

        return cluster;
    }

    private string GetStringValue(Dictionary<string, object> data, string key, string defaultValue = "")
    {
        if (data.TryGetValue(key, out var value) && value is JsonElement element)
        {
            return element.GetString() ?? defaultValue;
        }
        return defaultValue;
    }
}
