using Abstractions.Interfaces;
using Abstractions.Implementations;
using RequirementsAgent.Configuration;
using RequirementsAgent.Services;
using RequirementsAgent.Providers;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace RequirementsAgent;

public class RequirementsAgentFactory
{
    public static RequirementsAgent CreateAgent(ILLMProvider llmProvider, OpenAIConfig config, string? workspaceBaseDirectory = null)
    {
        // Create logging
        using var loggerFactory = LoggerFactory.Create(builder => builder.AddConsole());
        var toolCallLogger = new ToolCallLoggingService(loggerFactory.CreateLogger<ToolCallLoggingService>());

        // Create services
        var workspaceService = new WorkspaceService(workspaceBaseDirectory);
        var fileService = new RequirementsFileService(workspaceService);
        var changeLogService = new ChangeLogService(fileService, workspaceService);
        var idService = new IdGenerationService();
        var validationService = new JsonValidationService();
        var sessionHistory = new SessionHistoryManager();
        var contextManager = new RequirementsAgentContextManager(workspaceService, fileService, sessionHistory, changeLogService);
        var executionState = new InMemoryExecutionState();

        // Create agent
        return new RequirementsAgent(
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
            contextManager,
            config);
    }

    public static RequirementsAgent CreateAgentWithOpenAI(string? workspaceBaseDirectory = null)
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

    public static string GetWorkspaceInfo(RequirementsAgent agent)
    {
        // This would need to be exposed through the agent or services
        return "Workspace information available through agent services";
    }
}
