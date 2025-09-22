using System.Text.Json;
using DatabaseAgent.Models;

namespace DatabaseAgent.Services;

public class DatabaseFileService
{
    private readonly WorkspaceService _workspaceService;
    private readonly JsonSerializerOptions _jsonOptions;

    public DatabaseFileService(WorkspaceService workspaceService)
    {
        _workspaceService = workspaceService;
        _jsonOptions = new JsonSerializerOptions
        {
            WriteIndented = true,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            PropertyNameCaseInsensitive = true
        };
    }

    public async Task<DatabaseFile> LoadDatabaseAsync()
    {
        var filePath = _workspaceService.DatabaseFilePath;
        
        if (!File.Exists(filePath))
        {
            throw new FileNotFoundException($"Database file not found: {filePath}");
        }

        var json = await File.ReadAllTextAsync(filePath);
        var database = JsonSerializer.Deserialize<DatabaseFile>(json, _jsonOptions);
        
        if (database == null)
        {
            throw new InvalidOperationException("Failed to deserialize database file");
        }

        return database;
    }

    public async Task SaveDatabaseAsync(DatabaseFile database)
    {
        var filePath = _workspaceService.DatabaseFilePath;
        var json = JsonSerializer.Serialize(database, _jsonOptions);
        await File.WriteAllTextAsync(filePath, json);
    }

    public async Task<ChangeLogFile> LoadChangesAsync()
    {
        var filePath = _workspaceService.ChangesFilePath;
        
        if (!File.Exists(filePath))
        {
            return new ChangeLogFile
            {
                changes = new List<ChangeLog>(),
                metadata = new Dictionary<string, object>()
            };
        }

        var json = await File.ReadAllTextAsync(filePath);
        var changes = JsonSerializer.Deserialize<ChangeLogFile>(json, _jsonOptions);
        
        return changes ?? new ChangeLogFile
        {
            changes = new List<ChangeLog>(),
            metadata = new Dictionary<string, object>()
        };
    }

    public async Task SaveChangesAsync(ChangeLogFile changes)
    {
        var filePath = _workspaceService.ChangesFilePath;
        var json = JsonSerializer.Serialize(changes, _jsonOptions);
        await File.WriteAllTextAsync(filePath, json);
    }

    public async Task AddChangeLogAsync(ChangeLog changeLog)
    {
        var changes = await LoadChangesAsync();
        changes.changes.Add(changeLog);
        await SaveChangesAsync(changes);
    }

    public string GetDatabaseAsJson()
    {
        var filePath = _workspaceService.DatabaseFilePath;
        
        if (!File.Exists(filePath))
        {
            return "{}";
        }

        return File.ReadAllText(filePath);
    }

    public bool DatabaseExists()
    {
        return File.Exists(_workspaceService.DatabaseFilePath);
    }

    public bool ChangesExist()
    {
        return File.Exists(_workspaceService.ChangesFilePath);
    }
}
