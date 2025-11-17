using DatabaseAgent;
using DatabaseAgent.Services;
using Abstractions.Models;

namespace DatabaseAgent;

public class SimpleUI
{
    private readonly DatabaseAgent _agent;
    private readonly string _conversationId;

    public SimpleUI(DatabaseAgent agent)
    {
        _agent = agent;
        _conversationId = Guid.NewGuid().ToString(); // Generate one ID for the entire conversation
    }

    public async Task RunAsync()
    {
        Console.WriteLine("\n=== DatabaseAgent Simple UI ===");
        Console.WriteLine("Skriv 'exit' för att avsluta");
        Console.WriteLine("Skriv 'help' för hjälp");
        Console.WriteLine("Skriv 'status' för att se agentens status");
        Console.WriteLine();

        while (true)
        {
            Console.Write("Du: ");
            var input = Console.ReadLine();

            if (string.IsNullOrWhiteSpace(input))
                continue;

            if (input.ToLower() == "exit")
            {
                Console.WriteLine("Hej då!");
                break;
            }

            if (input.ToLower() == "help")
            {
                ShowHelp();
                continue;
            }

            if (input.ToLower() == "status")
            {
                ShowStatus();
                continue;
            }

            await ProcessUserInput(input);
        }
    }

    private async Task ProcessUserInput(string userInput)
    {
        try
        {
            Console.WriteLine("\nAgenten tänker...");
            
            var input = new AgentInput
            {
                Message = userInput,
                ExecutionId = _conversationId
            };

            var result = await _agent.ProcessAsync(input);

            Console.WriteLine($"\nSuccess: {result.Success}");
            
            if (!string.IsNullOrEmpty(result.Message))
            {
                Console.WriteLine($"Meddelande: {result.Message}");
            }

            // Display tool call logs
            var execId = result.ExecutionId ?? _conversationId;
            var toolCallLogs = _agent.GetToolCallLogs(execId);
            if (toolCallLogs.Any())
            {
                Console.WriteLine($"\nTool Calls Executed ({toolCallLogs.Count}):");
                foreach (var logEntry in toolCallLogs)
                {
                    var statusIcon = logEntry.Status switch
                    {
                        ToolCallStatus.Started => "Started",
                        ToolCallStatus.Completed => "Comleted",
                        ToolCallStatus.Failed => "Failed",
                        _ => "wth"
                    };

                    Console.WriteLine($"   {statusIcon} {logEntry.ToolName}");
                    
                    if (logEntry.Status == ToolCallStatus.Failed && !string.IsNullOrEmpty(logEntry.Error))
                    {
                        Console.WriteLine($"      Error: {logEntry.Error}");
                    }
                    else if (logEntry.Status == ToolCallStatus.Completed && logEntry.Result != null)
                    {
                        var resultSummary = GetResultSummary(logEntry.Result);
                        if (!string.IsNullOrEmpty(resultSummary))
                        {
                            Console.WriteLine($"      Result: {resultSummary}");
                        }
                    }
                }
            }

            if (!result.Success && !string.IsNullOrEmpty(result.Error))
            {
                Console.WriteLine($"Error: {result.Error}");
            }

            Console.WriteLine();
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Oväntat fel: {ex.Message}");
            Console.WriteLine();
        }
    }

    private void ShowHelp()
    {
        Console.WriteLine("\n=== Hjälp ===");
        Console.WriteLine("Exempel på frågor du kan ställa:");
        Console.WriteLine("- 'Skapa ett system för gymhantering'");
        Console.WriteLine("- 'Lägg till en klass för medlemmar'");
        Console.WriteLine("- 'Visa mig databasen'");
        Console.WriteLine("- 'Lägg till attribut till en klass'");
        Console.WriteLine();
        Console.WriteLine("Kommandon:");
        Console.WriteLine("- 'exit' - Avsluta programmet");
        Console.WriteLine("- 'help' - Visa denna hjälp");
        Console.WriteLine("- 'status' - Visa agentens status");
        Console.WriteLine();
    }

    private void ShowStatus()
    {
        Console.WriteLine("\n=== Agent Status ===");
        Console.WriteLine($"Agent: DatabaseAgent");
        Console.WriteLine($"Status: Aktiv");
        Console.WriteLine($"Verktyg: 7 tillgängliga");
        Console.WriteLine("  - create_application_with_groups_tool");
        Console.WriteLine("  - add_content_to_group_tool");
        Console.WriteLine("  - add_group_to_application_tool");
        Console.WriteLine("  - add_attributes_to_class_tool");
        Console.WriteLine("  - add_relations_to_class_tool");
        Console.WriteLine("  - add_clusters_to_class_tool");
        Console.WriteLine("  - send_message_to_user_tool");
        Console.WriteLine();
    }

    private string GetResultSummary(object? result)
    {
        if (result == null)
            return string.Empty;

        try
        {
            var json = System.Text.Json.JsonSerializer.Serialize(result, new System.Text.Json.JsonSerializerOptions { WriteIndented = false });
            if (json.Length > 100)
            {
                json = json.Substring(0, 97) + "...";
            }
            return json;
        }
        catch
        {
            return result.ToString() ?? string.Empty;
        }
    }
}
