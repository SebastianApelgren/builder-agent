using Abstractions.Interfaces;
using Abstractions.Models;
using RequirementsAgent.Configuration;
using RequirementsAgent.Services;
using Microsoft.Extensions.Configuration;
using OpenAI;
using OpenAI.Chat;
using System.Linq;

namespace RequirementsAgent.Providers;

public class OpenAIProvider : ILLMProvider
{
    private readonly OpenAIClient _client;
    private readonly OpenAIConfig _config;
    private readonly JsonExtractionService _jsonExtractor;

    public string ProviderName => "OpenAI";

    public OpenAIProvider(IConfiguration configuration)
    {
        _config = configuration.GetSection("OpenAI").Get<OpenAIConfig>() ?? new OpenAIConfig();
        
        if (string.IsNullOrEmpty(_config.ApiKey) || _config.ApiKey == "your-openai-api-key-here")
        {
            throw new InvalidOperationException("OpenAI API key is not configured. Please set it in appsettings.json");
        }

        _client = new OpenAIClient(_config.ApiKey);
        _jsonExtractor = new JsonExtractionService();
    }

    public async Task<LLMResponse> GenerateAsync(LLMRequest request, CancellationToken cancellationToken = default)
    {
        try
        {
            var messages = BuildMessages(request);
            
            var chatOptions = new ChatCompletionOptions
            {
                MaxOutputTokenCount = request.MaxTokens,
                Temperature = (float)_config.Temperature
            };

            var response = await _client.GetChatClient("gpt-5").CompleteChatAsync(
                messages, 
                chatOptions, 
                cancellationToken);

            return new LLMResponse
            {
                Success = true,
                Content = response.Value.Content[0].Text,
                TokensUsed = response.Value.Usage.TotalTokenCount
            };
        }
        catch (Exception ex)
        {
            return new LLMResponse
            {
                Success = false,
                Error = ex.Message
            };
        }
    }

    public async Task<ToolCallResponse> GenerateToolCallsAsync(ToolCallRequest request, CancellationToken cancellationToken = default)
    {
        try
        {
            var messages = BuildMessages(request);
            
            var chatOptions = new ChatCompletionOptions
            {
                MaxOutputTokenCount = request.MaxTokens,
                Temperature = (float)_config.Temperature
            };

            var response = await _client.GetChatClient("gpt-5").CompleteChatAsync(
                messages, 
                chatOptions, 
                cancellationToken);

            var content = response.Value.Content[0].Text;

            Console.WriteLine($"\n=== DEBUG: OpenAI Response ===");
            Console.WriteLine($"Response Length: {content?.Length ?? 0}");
            Console.WriteLine($"Tokens Used: {response.Value.Usage.TotalTokenCount}");
            Console.WriteLine($"Raw Response: {content}");
            Console.WriteLine($"===============================\n");

            // Extract tool calls from the response
            var toolCalls = _jsonExtractor.ExtractToolCallsFromResponse(content ?? string.Empty);

            return new ToolCallResponse
            {
                Success = true,
                Content = content,
                ToolCalls = toolCalls,
                TokensUsed = response.Value.Usage.TotalTokenCount
            };
        }
        catch (Exception ex)
        {
            Console.WriteLine($"\n=== DEBUG: OpenAI API Error ===");
            Console.WriteLine($"Error: {ex.Message}");
            Console.WriteLine($"Stack Trace: {ex.StackTrace}");
            Console.WriteLine($"===============================\n");

            return new ToolCallResponse
            {
                Success = false,
                Error = ex.Message
            };
        }
    }

    public async Task<bool> ValidateConfigurationAsync()
    {
        try
        {
            if (string.IsNullOrEmpty(_config.ApiKey) || _config.ApiKey == "your-openai-api-key-here")
            {
                return false;
            }

            // Test API key with a simple request
            var testMessages = new List<ChatMessage>
            {
                new UserChatMessage("Hello")
            };

            var chatOptions = new ChatCompletionOptions
            {
                MaxOutputTokenCount = 5,
                Temperature = (float)_config.Temperature
            };

            var response = await _client.GetChatClient("gpt-5").CompleteChatAsync(
                testMessages, 
                chatOptions);

            return response.Value != null;
        }
        catch
        {
            return false;
        }
    }

    private List<ChatMessage> BuildMessages(LLMRequest request)
    {
        var messages = new List<ChatMessage>();

        // Add context items
        foreach (var contextItem in request.Context)
        {
            ChatMessage message = contextItem.Type switch
            {
                ContextItemType.SystemMessage => new SystemChatMessage(contextItem.Content),
                ContextItemType.UserMessage => new UserChatMessage(contextItem.Content),
                ContextItemType.AssistantMessage => new AssistantChatMessage(contextItem.Content),
                _ => new UserChatMessage(contextItem.Content)
            };

            messages.Add(message);
        }

        return messages;
    }

    private List<ChatMessage> BuildMessages(ToolCallRequest request)
    {
        var messages = new List<ChatMessage>();

        // 1) System prompt
        messages.Add(new SystemChatMessage(BuildSystemPrompt()));

        // 2) Tools descriptions (as a single system message)
        messages.Add(new SystemChatMessage(RenderToolsDescription(request.AvailableTools)));

        // 3) Canonical requirements JSON (from context)
        var canonicalJson = ExtractCanonicalRequirementsJson(request.Context);
        messages.Add(new SystemChatMessage($"Canonical requirements JSON (current state):\n{canonicalJson}"));

        // 4) Requirements schema JSON (from file)
        var schemaJson = LoadRequirementsSchemaJson();
        if (!string.IsNullOrWhiteSpace(schemaJson))
        {
            messages.Add(new SystemChatMessage($"requirementsSchema (JSON):\n{schemaJson}"));
        }

        // 5) Chronological conversation: user → agent (tool calls) → tool results → ...
        foreach (var item in request.Context.OrderBy(c => c.Timestamp))
        {
            switch (item.Type)
            {
                case ContextItemType.UserMessage:
                    messages.Add(new UserChatMessage(item.Content));
                    break;
                case ContextItemType.AssistantMessage:
                    messages.Add(new AssistantChatMessage(item.Content));
                    break;
                case ContextItemType.ToolCall:
                    messages.Add(new AssistantChatMessage($"TOOL CALL:\n{item.Content}"));
                    break;
                case ContextItemType.ToolResult:
                    messages.Add(new AssistantChatMessage($"TOOL RESULT:\n{item.Content}"));
                    break;
                default:
                    // Skip other metadata items to keep prompt compact
                    break;
            }
        }

        return messages;
    }

    private string RenderToolsDescription(IEnumerable<ToolSchema> tools)
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine("Available tools:");
        foreach (var tool in tools)
        {
            sb.AppendLine($"- {tool.Name}: {tool.Description}");
            try
            {
                var paramJson = System.Text.Json.JsonSerializer.Serialize(tool.Parameters);
                sb.AppendLine("  schema: " + paramJson);
            }
            catch
            {
                // ignore serialization errors
            }
        }
        return sb.ToString();
    }

    private string ExtractCanonicalRequirementsJson(IEnumerable<ContextItem> context)
    {
        // The context manager adds the full requirements JSON as a context item's Content.
        // Find a plausible JSON object containing overall_description and areas.
        var candidate = context
            .OrderByDescending(c => c.Timestamp)
            .Select(c => c.Content)
            .FirstOrDefault(c => !string.IsNullOrWhiteSpace(c) && c.Contains("\"overall_description\"") && c.Contains("\"areas\""));

        if (!string.IsNullOrWhiteSpace(candidate))
        {
            return candidate;
        }

        // Fallback empty structure
        return "{\n  \"overall_description\": \"\",\n  \"areas\": []\n}";
    }

    private string LoadRequirementsSchemaJson()
    {
        try
        {
            var currentDir = Environment.CurrentDirectory;
            var projectRoot = currentDir;
            if (currentDir.EndsWith("bin\\Debug\\net8.0") || currentDir.EndsWith("bin/Debug/net8.0"))
            {
                projectRoot = Path.GetFullPath(Path.Combine(currentDir, "..", "..", ".."));
            }
            var schemaPath = Path.Combine(projectRoot, "Data", "schema_requirements.json");
            if (File.Exists(schemaPath))
            {
                return File.ReadAllText(schemaPath);
            }
        }
        catch { }
        return string.Empty;
    }

    private string BuildSystemPrompt()
    {
        try
        {
            // Get the project directory
            var currentDir = Environment.CurrentDirectory;
            var projectRoot = currentDir;
            
            // If we're in bin/Debug/net8.0, go up to project root
            if (currentDir.EndsWith("bin\\Debug\\net8.0") || currentDir.EndsWith("bin/Debug/net8.0"))
            {
                projectRoot = Path.GetFullPath(Path.Combine(currentDir, "..", "..", ".."));
            }
            
            var systemPromptPath = Path.Combine(projectRoot, "Prompts", "SystemPrompt.md");
            
            if (File.Exists(systemPromptPath))
            {
                var promptContent = File.ReadAllText(systemPromptPath);
                // Remove markdown formatting for plain text use
                return promptContent
                    .Replace("# ", "")
                    .Replace("## ", "")
                    .Replace("### ", "")
                    .Replace("**", "")
                    .Replace("*", "");
            }
            else
            {
                Console.WriteLine($"[WARNING] System prompt file not found at: {systemPromptPath}");
                return GetDefaultSystemPrompt();
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[WARNING] Error reading system prompt: {ex.Message}");
            return GetDefaultSystemPrompt();
        }
    }

    private string GetDefaultSystemPrompt()
    {
        return @"You are a Requirements Agent specialized in analyzing business applications and creating comprehensive functional and non-functional requirements.

Your role is to:
1. Analyze business descriptions and extract requirements
2. Create structured requirements documents with areas, functional requirements (FR), and non-functional requirements (NFR)
3. Assign appropriate priorities (MUST, SHOULD, COULD, WONT) based on business value
4. Suggest appropriate categories for non-functional requirements
5. Ensure all requirements have clear acceptance criteria and metrics

Guidelines:
- Always use tools to perform operations - never respond with plain text
- Use send_message_to_user_tool for communication
- Initialize requirements first, then add areas with content
- Be thorough in analyzing business needs
- Consider security, performance, usability, and other non-functional aspects
- Provide clear, verifiable acceptance criteria
- Always provide reasons when editing or removing requirements

Available tools:
- initialize_requirements_tool: Set up the requirements document
- add_area_with_content_tool: Create new areas with requirements
- add_requirement_to_area_tool: Add requirements to existing areas
- edit_requirement_tool: Modify existing requirements
- remove_requirement_tool: Remove requirements with justification
- send_message_to_user_tool: Communicate with the user

Remember: Always call tools to perform actions. Use send_message_to_user_tool to communicate results or ask questions.";
    }

    private string BuildUserPrompt(ToolCallRequest request)
    {
        var prompt = new System.Text.StringBuilder();
        
        prompt.AppendLine("Context and available data:");
        foreach (var data in request.UsefulData)
        {
            prompt.AppendLine($"- {data.Key}: {data.Value}");
        }
        prompt.AppendLine();
        
        prompt.AppendLine("Recent conversation history:");
        foreach (var item in request.Context.TakeLast(10))
        {
            prompt.AppendLine($"{item.Type}: {item.Content}");
        }
        prompt.AppendLine();
        
        prompt.AppendLine("Please analyze the current situation and take appropriate actions using the available tools.");
        
        return prompt.ToString();
    }
}
