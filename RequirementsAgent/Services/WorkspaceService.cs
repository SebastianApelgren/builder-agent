using System.Text.Json;
using RequirementsAgent.Models;

namespace RequirementsAgent.Services;

public class WorkspaceService
{
    private readonly string _baseDirectory;
    private readonly string _currentWorkspace;

    public WorkspaceService(string? baseDirectory = null)
    {
        if (baseDirectory != null)
        {
            _baseDirectory = baseDirectory;
        }
        else
        {
            // Get the project root directory (go up from bin/Debug/net8.0 to project root)
            var currentDir = Environment.CurrentDirectory;
            var projectRoot = currentDir;
            
            // If we're in bin/Debug/net8.0, go up to project root
            if (currentDir.EndsWith("bin\\Debug\\net8.0") || currentDir.EndsWith("bin/Debug/net8.0"))
            {
                projectRoot = Path.GetFullPath(Path.Combine(currentDir, "..", "..", ".."));
            }
            
            _baseDirectory = Path.Combine(projectRoot, "AgentWorkspaces");
        }
        
        _currentWorkspace = CreateTimestampedWorkspace();
    }

    public string CurrentWorkspace => _currentWorkspace;
    public string RequirementsFilePath => Path.Combine(_currentWorkspace, "requirements.json");
    public string ChangesFilePath => Path.Combine(_currentWorkspace, "requirements.changes");

    private string CreateTimestampedWorkspace()
    {
        var timestamp = DateTime.UtcNow.ToString("yyyyMMdd_HHmmss");
        var workspaceName = $"RequirementsAgent_{timestamp}";
        var workspacePath = Path.Combine(_baseDirectory, workspaceName);
        
        Directory.CreateDirectory(workspacePath);
        return workspacePath;
    }

    public void EnsureWorkspaceExists()
    {
        if (!Directory.Exists(_currentWorkspace))
        {
            Directory.CreateDirectory(_currentWorkspace);
        }
    }

    public void InitializeRequirements()
    {
        EnsureWorkspaceExists();
        
        // Create initial requirements.json if it doesn't exist
        if (!File.Exists(RequirementsFilePath))
        {
            var initialRequirements = new RequirementsFile
            {
                OverallDescription = "",
                Areas = new List<Area>()
            };

            var json = JsonSerializer.Serialize(initialRequirements, new JsonSerializerOptions
            {
                WriteIndented = true,
                PropertyNamingPolicy = JsonNamingPolicy.CamelCase
            });

            File.WriteAllText(RequirementsFilePath, json);
        }

        // Create initial changes file if it doesn't exist
        if (!File.Exists(ChangesFilePath))
        {
            var initialChanges = new ChangeLogFile
            {
                Changes = new List<ChangeLog>(),
                Metadata = new Dictionary<string, object>
                {
                    ["created"] = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ss.fffZ"),
                    ["version"] = "1.0.0",
                    ["workspace"] = _currentWorkspace
                }
            };

            var json = JsonSerializer.Serialize(initialChanges, new JsonSerializerOptions
            {
                WriteIndented = true,
                PropertyNamingPolicy = JsonNamingPolicy.CamelCase
            });

            File.WriteAllText(ChangesFilePath, json);
        }
    }

    public string GetWorkspaceInfo()
    {
        return $"Workspace: {_currentWorkspace}\n" +
               $"Requirements: {RequirementsFilePath}\n" +
               $"Changes: {ChangesFilePath}";
    }
}
