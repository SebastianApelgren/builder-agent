using System.Text.Json;
using DatabaseAgent.Models;

namespace DatabaseAgent.Services;

public class JsonValidationService
{
    private readonly JsonSerializerOptions _jsonOptions;

    public JsonValidationService()
    {
        _jsonOptions = new JsonSerializerOptions
        {
            WriteIndented = true,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            PropertyNameCaseInsensitive = true
        };
    }

    public ValidationResult ValidateDatabase(DatabaseFile database)
    {
        try
        {
            var json = JsonSerializer.Serialize(database, _jsonOptions);
            return ValidateJson(json);
        }
        catch (Exception ex)
        {
            return new ValidationResult
            {
                IsValid = false,
                Errors = new List<ValidationError>
                {
                    new ValidationError
                    {
                        Path = "",
                        Message = $"Database validation error: {ex.Message}",
                        ErrorType = "ValidationException"
                    }
                }
            };
        }
    }

    public ValidationResult ValidateJson(string json)
    {
        try
        {
            JsonDocument.Parse(json);
            return new ValidationResult { IsValid = true };
        }
        catch (JsonException ex)
        {
            return new ValidationResult
            {
                IsValid = false,
                Errors = new List<ValidationError>
                {
                    new ValidationError
                    {
                        Path = "",
                        Message = $"Invalid JSON: {ex.Message}",
                        ErrorType = "JsonException"
                    }
                }
            };
        }
    }

    public ValidationResult ValidateToolInput<T>(T input) where T : class
    {
        try
        {
            var json = JsonSerializer.Serialize(input, _jsonOptions);
            return ValidateJson(json);
        }
        catch (Exception ex)
        {
            return new ValidationResult
            {
                IsValid = false,
                Errors = new List<ValidationError>
                {
                    new ValidationError
                    {
                        Path = "",
                        Message = $"Validation error: {ex.Message}",
                        ErrorType = "ValidationException"
                    }
                }
            };
        }
    }

    public bool IsValidJson(string json)
    {
        try
        {
            JsonDocument.Parse(json);
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    public T? DeserializeToolInput<T>(string json) where T : class
    {
        try
        {
            return JsonSerializer.Deserialize<T>(json, _jsonOptions);
        }
        catch (JsonException ex)
        {
            throw new InvalidOperationException($"Failed to deserialize JSON: {ex.Message}", ex);
        }
    }
}

public class ValidationResult
{
    public bool IsValid { get; set; }
    public List<ValidationError> Errors { get; set; } = new();
}

public class ValidationError
{
    public string Path { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public string ErrorType { get; set; } = string.Empty;
}
