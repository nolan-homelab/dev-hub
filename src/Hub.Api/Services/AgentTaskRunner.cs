using System.ClientModel;
using Hub.Api.Realtime;
using Hub.Api.Models;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.AI;
using ModelContextProtocol.Client;

namespace Hub.Api.Services;

public sealed class AgentTaskRunner(
    IChatClient chatClient,
    IHubContext<AgentHub> hub,
    IConfiguration configuration,
    IHostEnvironment environment,
    WorkspaceService workspaces,
    ILogger<AgentTaskRunner> logger)
{
    public async Task<RunTaskResponse> RunAsync(RunTaskRequest request, CancellationToken cancellationToken)
    {
        var workspacePath = workspaces.ResolveWorkspace(request.WorkspacePath);
        await BroadcastAsync("status", $"Starting pipeline '{request.PipelineName}' in {workspacePath}", cancellationToken);

        await using var mcpClient = await ConnectMcpAsync(cancellationToken);
        await BroadcastAsync("status", "Connected to Hub.McpServer over stdio.", cancellationToken);

        var tools = await mcpClient.ListToolsAsync(cancellationToken: cancellationToken);
        var enabled = request.EnabledTools is { Count: > 0 }
            ? tools.Where(tool => request.EnabledTools.Contains(tool.Name, StringComparer.OrdinalIgnoreCase)).ToList()
            : tools.ToList();

        foreach (var tool in enabled)
        {
            await BroadcastAsync("tool", $"Available MCP tool: {tool.Name}", cancellationToken, tool.Name);
        }

        var standardsTool = tools.FirstOrDefault(tool => tool.Name.Equals("GetStandards", StringComparison.OrdinalIgnoreCase));
        var standards = standardsTool is null
            ? "Standards tool unavailable."
            : await InvokeToolAsync(standardsTool, new Dictionary<string, object?>(), cancellationToken);

        await BroadcastAsync("log", "Injected GetStandards() into the agent context.", cancellationToken, "GetStandards");

        var apiKey = configuration["XAI_API_KEY"] ?? Environment.GetEnvironmentVariable("XAI_API_KEY");
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            const string missingKey = "XAI_API_KEY is not configured. Set the environment variable before running a task.";
            await BroadcastAsync("status", missingKey, cancellationToken);
            throw new InvalidOperationException(missingKey);
        }

        var messages = new List<ChatMessage>
        {
            new(ChatRole.System, $"""
                You are the Dev Hub agent. Follow these coding standards exactly:

                {standards}

                Workspace: {workspacePath}
                Pipeline: {request.PipelineName}

                Use MCP tools when they help complete the task. After code changes, call VerifyBuild on the workspace.
                """),
            new(ChatRole.User, request.Prompt),
        };

        var options = new ChatOptions
        {
            Tools = [.. enabled],
        };

        await BroadcastAsync("status", "Running tool-calling loop via IChatClient.", cancellationToken);

        var updates = new List<ChatResponseUpdate>();
        await foreach (var update in chatClient.GetStreamingResponseAsync(messages, options, cancellationToken))
        {
            updates.Add(update);

            foreach (var content in update.Contents)
            {
                switch (content)
                {
                    case TextContent { Text: { Length: > 0 } text }:
                        await BroadcastAsync("log", text, cancellationToken);
                        break;
                    case FunctionCallContent call:
                        await BroadcastAsync("tool", $"Invoking {call.Name}", cancellationToken, call.Name);
                        break;
                    case FunctionResultContent result:
                        await BroadcastAsync("tool", $"Tool result: {Trim(result.Result?.ToString())}", cancellationToken, result.CallId);
                        break;
                }
            }
        }

        var responseText = string.Concat(updates.Select(update => update.Text));
        await BroadcastAsync("status", "Agent run completed.", cancellationToken);

        return new RunTaskResponse("completed", "Agent run completed.", responseText);
    }

    private async Task<McpClient> ConnectMcpAsync(CancellationToken cancellationToken)
    {
        var projectPath = configuration["Mcp:ProjectPath"]
            ?? Path.GetFullPath(Path.Combine(environment.ContentRootPath, "..", "Hub.McpServer", "Hub.McpServer.csproj"));
        var dllPath = configuration["Mcp:DllPath"]
            ?? Path.Combine(Path.GetDirectoryName(projectPath)!, "bin", "Debug", "net10.0", "Hub.McpServer.dll");

        if (!File.Exists(dllPath))
        {
            throw new FileNotFoundException("Build Hub.McpServer before running tasks.", dllPath);
        }

        var transport = new StdioClientTransport(new StdioClientTransportOptions
        {
            Name = "Hub.McpServer",
            Command = "dotnet",
            Arguments = [dllPath],
        });

        return await McpClient.CreateAsync(transport, cancellationToken: cancellationToken);
    }

    private async Task<string> InvokeToolAsync(
        McpClientTool tool,
        Dictionary<string, object?> arguments,
        CancellationToken cancellationToken)
    {
        await BroadcastAsync("tool", $"Invoking {tool.Name}", cancellationToken, tool.Name);
        var result = await tool.InvokeAsync(new AIFunctionArguments(arguments), cancellationToken);
        var text = result?.ToString() ?? string.Empty;
        await BroadcastAsync("tool", $"Tool result: {Trim(text)}", cancellationToken, tool.Name);
        return text;
    }

    private async Task BroadcastAsync(string kind, string message, CancellationToken cancellationToken, string? toolName = null)
    {
        logger.LogInformation("{Kind}: {Message}", kind, message);
        await hub.Clients.All.SendAsync(
            "agentEvent",
            new AgentEvent(kind, message, DateTimeOffset.UtcNow, toolName),
            cancellationToken);
    }

    private static string Trim(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return "(empty)";
        }

        return value.Length <= 500 ? value : value[..500] + "…";
    }
}

public static class ChatClientRegistration
{
    public static IServiceCollection AddXaiChatClient(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddSingleton<IChatClient>(_ =>
        {
            var apiKey = configuration["XAI_API_KEY"]
                ?? Environment.GetEnvironmentVariable("XAI_API_KEY")
                ?? "missing-xai-api-key";
            var model = configuration["XAI_MODEL"]
                ?? Environment.GetEnvironmentVariable("XAI_MODEL")
                ?? "grok-4.7";
            var endpoint = configuration["XAI_ENDPOINT"] ?? "https://api.x.ai/v1";

            var client = new OpenAI.OpenAIClient(
                new ApiKeyCredential(apiKey),
                new OpenAI.OpenAIClientOptions { Endpoint = new Uri(endpoint) });

            return new ChatClientBuilder(client.GetChatClient(model).AsIChatClient())
                .UseFunctionInvocation()
                .Build();
        });

        return services;
    }
}
