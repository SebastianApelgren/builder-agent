using System.Text.Json;
using System.Text.RegularExpressions;
using Abstractions.Models;

namespace RequirementsAgent.Services;

public class JsonExtractionService
{
    private readonly JsonSerializerOptions _jsonOptions;

    public JsonExtractionService()
    {
        _jsonOptions = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            WriteIndented = true
        };
    }

    public List<ToolCall> ExtractToolCallsFromResponse(string response)
    {
        var toolCalls = new List<ToolCall>();

        try
        {
            // First, try to parse the entire response as JSON
            var directParse = TryParseAsToolCalls(response ?? string.Empty);
            if (directParse.Any())
            {
                return directParse;
            }

            // If that fails, try to extract JSON from the response
            var extractedJson = ExtractJsonFromText(response);
            if (!string.IsNullOrEmpty(extractedJson))
            {
                var extractedParse = TryParseAsToolCalls(extractedJson);
                if (extractedParse.Any())
                {
                    return extractedParse;
                }
            }

            // If still no luck, try to find tool calls using regex patterns
            var regexExtracted = ExtractToolCallsWithRegex(response);
            if (regexExtracted.Any())
            {
                return regexExtracted;
            }
        }
        catch (Exception)
        {
            // Log error but don't expose to console
        }

        return toolCalls;
    }

    private List<ToolCall> TryParseAsToolCalls(string json)
    {
        var toolCalls = new List<ToolCall>();

        try
        {
            // Try parsing as single tool call
            var singleCall = JsonSerializer.Deserialize<ToolCall>(json ?? string.Empty, _jsonOptions);
            if (singleCall != null && !string.IsNullOrEmpty(singleCall.ToolName))
            {
                toolCalls.Add(singleCall);
                return toolCalls;
            }
        }
        catch (Exception ex)
        {
            _ = ex; // suppress
        }

        try
        {
            // Try parsing as array of tool calls
            var multipleCalls = JsonSerializer.Deserialize<List<ToolCall>>(json ?? string.Empty, _jsonOptions);
            if (multipleCalls != null && multipleCalls.Any())
            {
                var validCalls = multipleCalls.Where(call => !string.IsNullOrEmpty(call.ToolName)).ToList();
                return validCalls;
            }
        }
        catch (Exception ex)
        {
            _ = ex; // suppress
        }

        return toolCalls;
    }

    private string ExtractJsonFromText(string text)
    {
        // Look for JSON objects or arrays in the text
        // Updated patterns to handle nested objects and arrays better
        var jsonPatterns = new[]
        {
            @"\{[^{}]*""tool_name""[^{}]*\}",  // Single tool call (simple)
            @"\[[^\[\]]*\{[^{}]*""tool_name""[^{}]*\}[^\[\]]*\]",  // Array of tool calls (simple)
            @"\{.*?""tool_name"".*?\}",  // Single tool call (with nested objects)
            @"\[.*?\{.*?""tool_name"".*?\}.*?\]"  // Array of tool calls (with nested objects)
        };

        foreach (var pattern in jsonPatterns)
        {
            var matches = Regex.Matches(text, pattern, RegexOptions.IgnoreCase | RegexOptions.Singleline);
            if (matches.Count > 0)
            {
                // Return the first valid JSON match
                foreach (Match match in matches)
                {
                    try
                    {
                        var json = match.Value;
                        // Validate it's proper JSON
                        JsonDocument.Parse(json);
                        return json;
                    }
                    catch
                    {
                        // Continue to next match
                    }
                }
            }
        }

        return string.Empty;
    }

    private List<ToolCall> ExtractToolCallsWithRegex(string text)
    {
        var toolCalls = new List<ToolCall>();

        // Pattern to match tool calls in various formats
        var toolCallPattern = @"tool_name[""']?\s*:\s*[""']?([^""',\s]+)[""']?[^}]*parameters[""']?\s*:\s*(\{[^}]*\})";
        var matches = Regex.Matches(text, toolCallPattern, RegexOptions.IgnoreCase | RegexOptions.Singleline);

        foreach (Match match in matches)
        {
            try
            {
                var toolName = match.Groups[1].Value.Trim('"', '\'');
                var parametersJson = match.Groups[2].Value;

                var parameters = JsonSerializer.Deserialize<Dictionary<string, object>>(parametersJson, _jsonOptions);
                if (parameters != null)
                {
                    toolCalls.Add(new ToolCall
                    {
                        ToolName = toolName,
                        Parameters = parameters
                    });
                }
            }
            catch
            {
                // Skip invalid matches
            }
        }

        return toolCalls;
    }
}
