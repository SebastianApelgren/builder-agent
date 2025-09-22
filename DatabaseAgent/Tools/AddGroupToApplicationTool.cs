using Abstractions.Base;
using Abstractions.Models;
using DatabaseAgent.Models;
using DatabaseAgent.Services;

namespace DatabaseAgent.Tools;

public class AddGroupToApplicationTool : BaseTool
{
    private readonly DatabaseFileService _fileService;
    private readonly ChangeLogService _changeLogService;
    private readonly IdGenerationService _idService;
    private readonly JsonValidationService _validationService;

    public AddGroupToApplicationTool(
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

    public override string Name => "add_group_to_application_tool";
    public override string Description => "Add a new empty group to an existing application. This allows the agent to extend applications with additional groups as needed.";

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
                    ["description"] = "Name of the application to add the group to"
                },
                ["group_name"] = new Dictionary<string, object>
                {
                    ["type"] = "string",
                    ["description"] = "Name of the new group"
                },
                ["description"] = new Dictionary<string, object>
                {
                    ["type"] = "string",
                    ["description"] = "Optional description of the group (defaults to 'Group for {group_name}')"
                }
            },
            ["required"] = new[] { "app_name", "group_name" }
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
            var addInput = _validationService.DeserializeToolInput<AddGroupToApplicationInput>(
                System.Text.Json.JsonSerializer.Serialize(input.Parameters));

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

            // Check if database exists
            if (!_fileService.DatabaseExists())
            {
                return new ToolResult
                {
                    Success = false,
                    ToolName = Name,
                    Error = "Database file not found. Please initialize the database first.",
                    ExecutionId = input.ExecutionId
                };
            }

            // Load current database
            var database = await _fileService.LoadDatabaseAsync();

            // Find the application
            Application? targetApp = null;
            int appIndex = -1;

            for (int i = 0; i < database.applications.Count; i++)
            {
                var app = database.applications[i];
                if (app.name.GetLabel("en") == addInput.app_name)
                {
                    targetApp = app;
                    appIndex = i;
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

            // Check if group already exists
            foreach (var group in targetApp.db_groups)
            {
                if (group.name.GetLabel("en") == addInput.group_name)
                {
                    return new ToolResult
                    {
                        Success = false,
                        ToolName = Name,
                        Error = $"Group '{addInput.group_name}' already exists in application '{addInput.app_name}'",
                        ExecutionId = input.ExecutionId
                    };
                }
            }

            // Ensure db_groups array exists
            if (targetApp.db_groups == null)
            {
                targetApp.db_groups = new List<DBGroup>();
            }

            // Create new group
            var groupIndex = targetApp.db_groups.Count;
            var newGroup = new DBGroup
            {
                _id = _idService.GenerateJsonPath(appIndex, groupIndex),
                _cmd = "created",
                uid = _idService.GenerateUid(),
                key = _idService.GenerateKey(),
                name = new LocalizedLabel(),
                description = string.IsNullOrWhiteSpace(addInput.description) ? $"Group for {addInput.group_name}" : addInput.description,
                _primary_key = "uid",
                db_classes = new List<DBClass>()
            };

            // Set group name
            newGroup.name.SetLabel("en", addInput.group_name);

            // Add to application
            targetApp.db_groups.Add(newGroup);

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
            await _changeLogService.LogGroupAddedAsync(addInput.app_name, addInput.group_name);

            return new ToolResult
            {
                Success = true,
                ToolName = Name,
                Data = new
                {
                    app_name = addInput.app_name,
                    group_name = addInput.group_name,
                    total_groups = targetApp.db_groups.Count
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
                Error = $"Error adding group to application: {ex.Message}",
                ExecutionId = input.ExecutionId
            };
        }
    }
}
