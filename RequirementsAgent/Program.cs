using Abstractions.Models;
using RequirementsAgent.Services;

namespace RequirementsAgent;

internal class Program
{
    static async Task Main(string[] args)
    {
        Console.WriteLine("=== Requirements Agent ===");
        Console.WriteLine("This agent analyzes business applications and creates comprehensive requirements documents.");
        Console.WriteLine("Type 'exit' to quit, 'help' for commands.\n");

        try
        {
            // Create agent
            var agent = RequirementsAgentFactory.CreateAgentWithOpenAI();
            Console.WriteLine("[OK] Requirements Agent initialized successfully!\n");

            var executionId = Guid.NewGuid().ToString();
            string? userInput;

            do
            {
                Console.Write("You: ");
                userInput = Console.ReadLine();

                if (string.IsNullOrWhiteSpace(userInput) || userInput.ToLower() == "exit")
                    break;

                if (userInput.ToLower() == "help")
                {
                    ShowHelp();
                    continue;
                }

                if (userInput.ToLower() == "status")
                {
                    ShowStatus(agent);
                    continue;
                }

                Console.WriteLine("\n[AI] Requirements Agent is analyzing...\n");

                // Process user input
                var input = new AgentInput
                {
                    Message = userInput,
                    ExecutionId = executionId,
                    Context = new Dictionary<string, object>()
                };

                var result = await agent.ProcessAsync(input);

                if (result.Success)
                {
                    Console.WriteLine($"Agent: {result.Message}\n");
                    
                    // Show tool call logs
                    var logs = agent.GetToolCallLogs(executionId);
                    if (logs.Any())
                    {
                        Console.WriteLine("[LOG] Tool Call Log:");
                        foreach (var log in logs.TakeLast(5))
                        {
                            var status = log.Status == "Completed" ? "[OK]" : log.Status == "Failed" ? "[FAIL]" : "[RUNNING]";
                            Console.WriteLine($"  {status} {log.ToolName} ({log.Duration?.TotalSeconds:F1}s)");
                        }
                        Console.WriteLine();
                    }
                }
                else
                {
                    Console.WriteLine($"[ERROR] Error: {result.Error}\n");
                }

            } while (true);

            Console.WriteLine("\n[INFO] Goodbye! Requirements Agent session ended.");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[FATAL] Fatal error: {ex.Message}");
            Console.WriteLine($"Stack trace: {ex.StackTrace}");
        }
    }

    private static void ShowHelp()
    {
        Console.WriteLine("\n[HELP] Available Commands:");
        Console.WriteLine("  help     - Show this help message");
        Console.WriteLine("  status   - Show agent status and capabilities");
        Console.WriteLine("  exit     - Exit the program");
        Console.WriteLine("\n[USAGE] Usage:");
        Console.WriteLine("  Describe your business application or idea, and the agent will create");
        Console.WriteLine("  comprehensive functional and non-functional requirements for it.");
        Console.WriteLine("\n  Example: \"I want to build an e-commerce platform for selling books\"\n");
    }

    private static void ShowStatus(RequirementsAgent agent)
    {
        Console.WriteLine("\n[STATUS] Agent Status:");
        Console.WriteLine($"  Status: {agent.Status}");
        Console.WriteLine($"  ID: {agent.Id}");
        Console.WriteLine($"  Name: {agent.Name}");
        
        var capabilities = agent.GetCapabilitiesAsync().Result;
        Console.WriteLine($"  Available Tools: {string.Join(", ", capabilities.AvailableTools)}");
        Console.WriteLine($"  Max Context Tokens: {capabilities.MaxContextTokens:N0}");
        Console.WriteLine($"  Supported Languages: {string.Join(", ", capabilities.SupportedLanguages)}");
        Console.WriteLine();
    }
}
