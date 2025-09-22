using System.Text.Json;

namespace DatabaseAgent.Models;

public class DatabaseFile
{
    public string _id { get; set; } = string.Empty;
    public string _cmd { get; set; } = "none";
    public string key { get; set; } = string.Empty;
    public int uid { get; set; }
    public List<Application> applications { get; set; } = new();
}

public class Application
{
    public string _id { get; set; } = string.Empty;
    public string _cmd { get; set; } = "none";
    public int uid { get; set; }
    public string key { get; set; } = string.Empty;
    public string description { get; set; } = string.Empty;
    public LocalizedLabel name { get; set; } = new();
    public string _primary_key { get; set; } = "uid";
    public List<DBGroup> db_groups { get; set; } = new();
}

public class DBGroup
{
    public string _id { get; set; } = string.Empty;
    public string _cmd { get; set; } = "none";
    public int uid { get; set; }
    public string key { get; set; } = string.Empty;
    public string description { get; set; } = string.Empty;
    public LocalizedLabel name { get; set; } = new();
    public string _primary_key { get; set; } = "uid";
    public List<DBClass> db_classes { get; set; } = new();
}

public class DBClass
{
    public string _id { get; set; } = string.Empty;
    public string _cmd { get; set; } = "none";
    public int uid { get; set; }
    public string key { get; set; } = string.Empty;
    public string description { get; set; } = string.Empty;
    public LocalizedLabel name { get; set; } = new();
    public string _primary_key { get; set; } = "uid";
    public bool own_segment { get; set; }
    public bool own_cluster { get; set; }
    public List<DBAttribute> attributes { get; set; } = new();
    public List<object> out_relations { get; set; } = new();
    public List<object> in_relations { get; set; } = new();
    public List<DBCluster> clusters { get; set; } = new();
}

public class DBAttribute
{
    public string _id { get; set; } = string.Empty;
    public string _cmd { get; set; } = "none";
    public int uid { get; set; }
    public string key { get; set; } = string.Empty;
    public string description { get; set; } = string.Empty;
    public int type { get; set; }
    public LocalizedLabel name { get; set; } = new();
    public string _primary_key { get; set; } = "uid";
    public string cluster { get; set; } = string.Empty;
    public string default_string { get; set; } = string.Empty;
    public bool? default_bool { get; set; }
    public long? default_long { get; set; }
    public double? default_double { get; set; }
    public bool is_name { get; set; }
    public int? numeric_length { get; set; }
    public int? numeric_decimals { get; set; }
    public int? size { get; set; }
    public bool is_primary_key { get; set; }
    public LocalizedLabel label { get; set; } = new();
    public List<DBEnum> enums { get; set; } = new();
}

public class DBRelation
{
    public string _id { get; set; } = string.Empty;
    public string _cmd { get; set; } = "none";
    public int uid { get; set; }
    public string key { get; set; } = string.Empty;
    public string out_name { get; set; } = string.Empty;
    public string _primary_key { get; set; } = "uid";
    public int out_cardinality { get; set; }
    public bool out_can_create_by { get; set; }
    public bool out_is_component { get; set; }
    public LocalizedLabel out_label { get; set; } = new();
    public string out_description { get; set; } = string.Empty;
    public string in_name { get; set; } = string.Empty;
    public int in_cardinality { get; set; }
    public bool in_is_parent { get; set; }
    public LocalizedLabel in_label { get; set; } = new();
    public string in_description { get; set; } = string.Empty;
    public string out_class { get; set; } = string.Empty;
    public string out_cluster { get; set; } = string.Empty;
    public string in_class { get; set; } = string.Empty;
    public string in_cluster { get; set; } = string.Empty;
}

public class DBCluster
{
    public string _id { get; set; } = string.Empty;
    public string _cmd { get; set; } = "none";
    public int uid { get; set; }
    public string key { get; set; } = string.Empty;
    public string description { get; set; } = string.Empty;
    public LocalizedLabel name { get; set; } = new();
    public string _primary_key { get; set; } = "uid";
    public List<string> attributes { get; set; } = new();
    public List<string> out_relations { get; set; } = new();
    public List<string> in_relations { get; set; } = new();
}

public class DBEnum
{
    public string _id { get; set; } = string.Empty;
    public string _cmd { get; set; } = "none";
    public int uid { get; set; }
    public string key { get; set; } = string.Empty;
    public LocalizedLabel label { get; set; } = new();
    public string value { get; set; } = string.Empty;
    public string description { get; set; } = string.Empty;
    public string code_label { get; set; } = string.Empty;
}

public class LocalizedLabel
{
    public Dictionary<string, string> Labels { get; set; } = new();
    
    public string GetLabel(string languageCode = "en")
    {
        return Labels.TryGetValue(languageCode, out var label) ? label : string.Empty;
    }
    
    public void SetLabel(string languageCode, string value)
    {
        Labels[languageCode] = value;
    }
}

public class ChangeLog
{
    public string timestamp { get; set; } = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ss.fffZ");
    public string change_type { get; set; } = string.Empty;
    public string details { get; set; } = string.Empty;
    public Dictionary<string, object> metadata { get; set; } = new();
    public List<ChangeOperation> operations { get; set; } = new();
}

public class ChangeOperation
{
    public string operation_type { get; set; } = string.Empty; // "create", "update", "delete"
    public string target_type { get; set; } = string.Empty; // "application", "group", "class", "attribute", "relation", "cluster"
    public string target_id { get; set; } = string.Empty;
    public string target_name { get; set; } = string.Empty;
    public Dictionary<string, object> old_values { get; set; } = new();
    public Dictionary<string, object> new_values { get; set; } = new();
    public string description { get; set; } = string.Empty;
}

public class ChangeLogFile
{
    public List<ChangeLog> changes { get; set; } = new();
    public Dictionary<string, object> metadata { get; set; } = new();
}
