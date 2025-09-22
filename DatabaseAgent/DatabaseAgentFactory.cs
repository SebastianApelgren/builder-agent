using Abstractions.Interfaces;
using Abstractions.Implementations;
using DatabaseAgent.Configuration;
using DatabaseAgent.Services;
using DatabaseAgent.Providers;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace DatabaseAgent;

public class DatabaseAgentFactory
{
    public static DatabaseAgent CreateAgent(ILLMProvider llmProvider, OpenAIConfig config, string? workspaceBaseDirectory = null)
    {
        // Create logging
        using var loggerFactory = LoggerFactory.Create(builder => builder.AddConsole());
        var toolCallLogger = new ToolCallLoggingService(loggerFactory.CreateLogger<ToolCallLoggingService>());

        // Create services
        var workspaceService = new WorkspaceService(workspaceBaseDirectory);
        var fileService = new DatabaseFileService(workspaceService);
        var changeLogService = new ChangeLogService(fileService);
        var idService = new IdGenerationService();
        var validationService = new JsonValidationService();
        var sessionHistory = new SessionHistoryManager();
        var contextManager = new DatabaseAgentContextManager(workspaceService, fileService, sessionHistory);
        var executionState = new InMemoryExecutionState();

        // Create agent
        return new DatabaseAgent(
            llmProvider,
            contextManager,
            executionState,
            workspaceService,
            fileService,
            changeLogService,
            idService,
            validationService,
            sessionHistory,
            toolCallLogger,
            config);
    }

    public static DatabaseAgent CreateAgentWithOpenAI(string? workspaceBaseDirectory = null)
    {
        // Load configuration
        var configuration = new ConfigurationBuilder()
            .SetBasePath(Directory.GetCurrentDirectory())
            .AddJsonFile("appsettings.json", optional: false, reloadOnChange: true)
            .Build();

        // Get OpenAI configuration
        var openAIConfig = configuration.GetSection("OpenAI").Get<OpenAIConfig>() ?? new OpenAIConfig();

        // Create OpenAI provider
        var llmProvider = new OpenAIProvider(configuration);

        return CreateAgent(llmProvider, openAIConfig, workspaceBaseDirectory);
    }

    public static string GetWorkspaceInfo(DatabaseAgent agent)
    {
        // This would need to be exposed through the agent or services
        return "Workspace information available through agent services";
    }
}
