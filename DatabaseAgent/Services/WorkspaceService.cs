using System.Text.Json;
using DatabaseAgent.Models;

namespace DatabaseAgent.Services;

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
    public string DatabaseFilePath => Path.Combine(_currentWorkspace, "database.json");
    public string ChangesFilePath => Path.Combine(_currentWorkspace, "database.changes");

    private string CreateTimestampedWorkspace()
    {
        var timestamp = DateTime.UtcNow.ToString("yyyyMMdd_HHmmss");
        var workspaceName = $"DatabaseAgent_{timestamp}";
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

    public void InitializeDatabase()
    {
        EnsureWorkspaceExists();
        
        // Create initial database.json if it doesn't exist
        if (!File.Exists(DatabaseFilePath))
        {
            var initialDatabase = new DatabaseFile
            {
                _id = "$",
                _cmd = "none",
                key = "",
                uid = 0,
                applications = new List<Application>()
            };

            var json = JsonSerializer.Serialize(initialDatabase, new JsonSerializerOptions
            {
                WriteIndented = true,
                PropertyNamingPolicy = JsonNamingPolicy.CamelCase
            });

            File.WriteAllText(DatabaseFilePath, json);
        }

        // Create initial changes file if it doesn't exist
        if (!File.Exists(ChangesFilePath))
        {
            var initialChanges = new ChangeLogFile
            {
                changes = new List<ChangeLog>(),
                metadata = new Dictionary<string, object>
                {
                    ["created"] = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ss.fffZ"),
                    ["version"] = "2.0.0",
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
               $"Database: {DatabaseFilePath}\n" +
               $"Changes: {ChangesFilePath}";
    }
}
