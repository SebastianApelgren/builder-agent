using Abstractions.Base;
using Abstractions.Models;
using DatabaseAgent.Models;
using DatabaseAgent.Services;
using System.Text.Json;

namespace DatabaseAgent.Tools;

public class SendMessageToUserTool : BaseTool
{
    private readonly JsonValidationService _validationService;

    public SendMessageToUserTool(JsonValidationService validationService)
    {
        _validationService = validationService;
    }

    public override string Name => "send_message_to_user_tool";
    public override string Description => "Send a message to the user. Use this when you need to communicate with the user, ask for clarification, provide updates, or indicate completion of operations.";

    public override ToolSchema Schema => new ToolSchema
    {
        Name = Name,
        Description = Description,
        Parameters = new Dictionary<string, object>
        {
            ["type"] = "object",
            ["properties"] = new Dictionary<string, object>
            {
                ["message"] = new Dictionary<string, object>
                {
                    ["type"] = "string",
                    ["description"] = "The message to send to the user"
                }
            },
            ["required"] = new[] { "message" }
        }
    };

    public override Task<ToolResult> ExecuteAsync(ToolInput input, CancellationToken cancellationToken = default)
    {
        try
        {
            // Validate input
            var validationResult = _validationService.ValidateToolInput(input);
            if (!validationResult.IsValid)
            {
                return Task.FromResult(new ToolResult
                {
                    Success = false,
                    ToolName = Name,
                    Error = $"Invalid input: {string.Join(", ", validationResult.Errors.Select(e => e.Message))}",
                    ExecutionId = input.ExecutionId
                });
            }

            // Deserialize input
            var messageInput = _validationService.DeserializeToolInput<SendMessageToUserInput>(
                JsonSerializer.Serialize(input.Parameters));

            if (messageInput == null)
            {
                return Task.FromResult(new ToolResult
                {
                    Success = false,
                    ToolName = Name,
                    Error = "Failed to deserialize input parameters",
                    ExecutionId = input.ExecutionId
                });
            }

            // Validate required fields
            if (string.IsNullOrWhiteSpace(messageInput.message))
            {
                return Task.FromResult(new ToolResult
                {
                    Success = false,
                    ToolName = Name,
                    Error = "Message is required",
                    ExecutionId = input.ExecutionId
                });
            }

            return Task.FromResult(new ToolResult
            {
                Success = true,
                ToolName = Name,
                Data = new
                {
                    message = messageInput.message
                },
                ExecutionId = input.ExecutionId
            });
        }
        catch (Exception ex)
        {
            return Task.FromResult(new ToolResult
            {
                Success = false,
                ToolName = Name,
                Error = $"Error sending message to user: {ex.Message}",
                ExecutionId = input.ExecutionId
            });
        }
    }
}