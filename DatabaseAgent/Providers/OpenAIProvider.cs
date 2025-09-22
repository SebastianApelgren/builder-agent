using Abstractions.Interfaces;
using Abstractions.Models;
using DatabaseAgent.Configuration;
using DatabaseAgent.Services;
using Microsoft.Extensions.Configuration;
using OpenAI;
using OpenAI.Chat;
using System.Linq;

namespace DatabaseAgent.Providers;

public class OpenAIProvider : ILLMProvider
{
    private readonly OpenAIClient _client;
    private readonly OpenAIConfig _config;
    private readonly JsonExtractionService _jsonExtractor;

    public string ProviderName => "OpenAI";

    public OpenAIProvider(IConfiguration configuration)
    {
        _config = configuration.GetSection("OpenAI").Get<OpenAIConfig>() ?? new OpenAIConfig();
        
        if (string.IsNullOrEmpty(_config.ApiKey) || _config.ApiKey == "YOUR_OPENAI_API_KEY_HERE")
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
            if (string.IsNullOrEmpty(_config.ApiKey) || _config.ApiKey == "YOUR_OPENAI_API_KEY_HERE")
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
}