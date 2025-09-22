using Abstractions.Base;
using Abstractions.Models;
using DatabaseAgent.Models;
using DatabaseAgent.Services;
using System.Text.Json;

namespace DatabaseAgent.Tools;

public class CreateApplicationWithGroupsTool : BaseTool
{
    private readonly DatabaseFileService _fileService;
    private readonly ChangeLogService _changeLogService;
    private readonly IdGenerationService _idService;
    private readonly JsonValidationService _validationService;

    public CreateApplicationWithGroupsTool(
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

    public override string Name => "create_application_with_groups_tool";
    public override string Description => "Create a new application with empty groups. This is a faster and more reliable approach than creating everything at once.";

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
                    ["description"] = "Name of the new application"
                },
                ["description"] = new Dictionary<string, object>
                {
                    ["type"] = "string",
                    ["description"] = "Description of the application"
                },
                ["group_names"] = new Dictionary<string, object>
                {
                    ["type"] = "array",
                    ["items"] = new Dictionary<string, object>
                    {
                        ["type"] = "string"
                    },
                    ["description"] = "List of group names to create (groups will be empty initially)"
                }
            },
            ["required"] = new[] { "app_name", "description", "group_names" }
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
            var createInput = _validationService.DeserializeToolInput<CreateApplicationWithGroupsInput>(
                JsonSerializer.Serialize(input.Parameters));

            if (createInput == null)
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
            if (string.IsNullOrWhiteSpace(createInput.app_name))
            {
                return new ToolResult
                {
                    Success = false,
                    ToolName = Name,
                    Error = "Application name is required",
                    ExecutionId = input.ExecutionId
                };
            }

            if (createInput.group_names == null || createInput.group_names.Count == 0)
            {
                return new ToolResult
                {
                    Success = false,
                    ToolName = Name,
                    Error = "At least one group name is required",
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

            // Check if application already exists
            foreach (var app in database.applications)
            {
                if (app.name.GetLabel("en") == createInput.app_name)
                {
                    return new ToolResult
                    {
                        Success = false,
                        ToolName = Name,
                        Error = $"Application '{createInput.app_name}' already exists",
                        ExecutionId = input.ExecutionId
                    };
                }
            }

            // Create new application with empty groups
            var appIndex = database.applications.Count;
            var newApp = new Application
            {
                _id = _idService.GenerateJsonPath(appIndex),
                _cmd = "created",
                uid = _idService.GenerateUid(),
                key = _idService.GenerateKey(),
                name = new LocalizedLabel(),
                description = createInput.description,
                _primary_key = "uid",
                db_groups = new List<DBGroup>()
            };

            // Set application name
            newApp.name.SetLabel("en", createInput.app_name);

            // Add empty groups
            for (int i = 0; i < createInput.group_names.Count; i++)
            {
                var groupName = createInput.group_names[i];
                var group = new DBGroup
                {
                    _id = _idService.GenerateJsonPath(appIndex, i),
                    _cmd = "created",
                    uid = _idService.GenerateUid(),
                    key = _idService.GenerateKey(),
                    name = new LocalizedLabel(),
                    description = $"Group for {groupName}",
                    _primary_key = "uid",
                    db_classes = new List<DBClass>()
                };

                group.name.SetLabel("en", groupName);
                newApp.db_groups.Add(group);
            }

            // Add to database
            database.applications.Add(newApp);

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
            await _changeLogService.LogApplicationCreatedAsync(createInput.app_name, createInput.group_names);

            return new ToolResult
            {
                Success = true,
                ToolName = Name,
                Data = new
                {
                    app_name = createInput.app_name,
                    groups_created = createInput.group_names.Count,
                    group_names = createInput.group_names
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
                Error = $"Error creating application with groups: {ex.Message}",
                ExecutionId = input.ExecutionId
            };
        }
    }
}
