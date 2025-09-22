namespace DatabaseAgent.Configuration;

public class OpenAIConfig
{
    public string ApiKey { get; set; } = string.Empty;
    public string Model { get; set; } = "gpt-4o";
    public int MaxTokens { get; set; } = 4000;
    public double Temperature { get; set; } = 1.0;
}
