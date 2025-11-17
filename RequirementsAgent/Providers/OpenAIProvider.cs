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

    public string Name => "OpenAI";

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

            // Extract tool calls from the response
            var toolCalls = _jsonExtractor.ExtractToolCallsFromResponse(content ?? string.Empty);

            return new ToolCallResponse
            {
                Success = true,
                Content = content ?? string.Empty,
                ToolCalls = toolCalls,
                TokensUsed = response.Value.Usage.TotalTokenCount
            };
        }
        catch (Exception ex)
        {
            return new ToolCallResponse
            {
                Success = false,
                Error = ex.Message
            };
        }
    }

    private List<ChatMessage> BuildMessages(ToolCallRequest request)
    {
        var messages = new List<ChatMessage>();

        // Include available tools description compiled from schemas
        messages.Add(new SystemChatMessage(RenderToolsDescription(request.AvailableTools)));

        // Map context items directly to chat messages (system/user/assistant)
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
}
