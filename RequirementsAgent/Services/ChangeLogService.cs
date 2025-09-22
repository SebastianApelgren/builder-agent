using System.Text.Json;
using RequirementsAgent.Models;

namespace RequirementsAgent.Services;

public class ChangeLogService
{
    private readonly RequirementsFileService _fileService;
    private readonly WorkspaceService _workspaceService;

    public ChangeLogService(RequirementsFileService fileService, WorkspaceService workspaceService)
    {
        _fileService = fileService;
        _workspaceService = workspaceService;
    }

    public void LogChange(string action, string targetType, string targetId, string description, string reason = "", Dictionary<string, object>? changes = null)
    {
        var changeLog = LoadChangeLog();
        
        var newChange = new ChangeLog
        {
            Id = Guid.NewGuid().ToString(),
            Timestamp = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ss.fffZ"),
            Action = action,
            TargetType = targetType,
            TargetId = targetId,
            Description = description,
            Reason = reason,
            Changes = changes ?? new Dictionary<string, object>()
        };

        changeLog.Changes.Add(newChange);
        SaveChangeLog(changeLog);
    }

    public ChangeLogFile LoadChangeLog()
    {
        var filePath = _workspaceService.ChangesFilePath;
        
        if (!File.Exists(filePath))
        {
            return new ChangeLogFile
            {
                Changes = new List<ChangeLog>(),
                Metadata = new Dictionary<string, object>
                {
                    ["created"] = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ss.fffZ"),
                    ["version"] = "1.0.0",
                    ["workspace"] = _workspaceService.CurrentWorkspace
                }
            };
        }

        var json = File.ReadAllText(filePath);
        return JsonSerializer.Deserialize<ChangeLogFile>(json, new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        }) ?? new ChangeLogFile();
    }

    private void SaveChangeLog(ChangeLogFile changeLog)
    {
        var filePath = _workspaceService.ChangesFilePath;
        
        var json = JsonSerializer.Serialize(changeLog, new JsonSerializerOptions
        {
            WriteIndented = true,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        });

        File.WriteAllText(filePath, json);
    }

    public List<ChangeLog> GetChangesForTarget(string targetType, string targetId)
    {
        var changeLog = LoadChangeLog();
        return changeLog.Changes
            .Where(c => c.TargetType == targetType && c.TargetId == targetId)
            .OrderBy(c => c.Timestamp)
            .ToList();
    }

    public List<ChangeLog> GetAllChanges()
    {
        var changeLog = LoadChangeLog();
        return changeLog.Changes.OrderBy(c => c.Timestamp).ToList();
    }
}
