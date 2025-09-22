namespace DatabaseAgent.Models;

public class CreateApplicationWithGroupsInput
{
    public string app_name { get; set; } = string.Empty;
    public string description { get; set; } = string.Empty;
    public List<string> group_names { get; set; } = new();
}

public class AddContentToGroupInput
{
    public string app_name { get; set; } = string.Empty;
    public string group_name { get; set; } = string.Empty;
    public string classes_json { get; set; } = string.Empty;
}

public class AddGroupToApplicationInput
{
    public string app_name { get; set; } = string.Empty;
    public string group_name { get; set; } = string.Empty;
    public string description { get; set; } = string.Empty;
}

public class AddAttributesToClassInput
{
    public string app_name { get; set; } = string.Empty;
    public string group_name { get; set; } = string.Empty;
    public string class_name { get; set; } = string.Empty;
    public string attributes_json { get; set; } = string.Empty;
}

public class AddRelationsToClassInput
{
    public string app_name { get; set; } = string.Empty;
    public string group_name { get; set; } = string.Empty;
    public string class_name { get; set; } = string.Empty;
    public string relations_json { get; set; } = string.Empty;
}

public class AddClustersToClassInput
{
    public string app_name { get; set; } = string.Empty;
    public string group_name { get; set; } = string.Empty;
    public string class_name { get; set; } = string.Empty;
    public string clusters_json { get; set; } = string.Empty;
}

public class SendMessageToUserInput
{
    public string message { get; set; } = string.Empty;
}