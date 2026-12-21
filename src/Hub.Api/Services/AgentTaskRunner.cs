using System.ClientModel;
using System.Text.Json;
using System.Text.RegularExpressions;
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
    private static readonly (string PipelinePrefix, string ToolName, string DefaultModel)[] PhaseMap =
    [
        ("Phase 1", "Phase1_StartResearch", "grok-4.7"),
        ("Phase 2", "Phase2_OptimizeAndStage", "grok-4.7"),
        ("Phase 3", "Phase3_PlanSprints", "grok-4.7"),
        ("Phase 4", "Phase4_InitBranch", "composer-2.5"),
        ("Phase 5", "Phase5_ReviewPlanAndScaffold", "grok-4.7"),
        ("Phase 6", "Phase6_ExecuteSprint", "composer-2.5"),
        ("Phase 7", "Phase7_EndToEndVerify", "grok-4.7"),
        ("Phase 8", "Phase8_PrepareRelease", "composer-2.5"),
    ];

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

        var phaseContext = await TryBootstrapPhaseAsync(tools, workspacePath, request, cancellationToken);
        var standardsExcerpt = phaseContext is not null
            ? phaseContext
            : await LoadLightStandardsAsync(tools, workspacePath, cancellationToken);

        var apiKey = configuration["XAI_API_KEY"] ?? Environment.GetEnvironmentVariable("XAI_API_KEY");
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            const string missingKey = "XAI_API_KEY is not configured. Set the environment variable before running a task.";
            await BroadcastAsync("status", missingKey, cancellationToken);
            throw new InvalidOperationException(missingKey);
        }

        var recommendedModel = ResolveRecommendedModel(workspacePath, request.PipelineName);
        var messages = new List<ChatMessage>
        {
            new(ChatRole.System, $"""
                You are the Dev Hub agent. Workspace: {workspacePath}
                Pipeline: {request.PipelineName}
                Recommended model for this phase: {recommendedModel}

                {standardsExcerpt}

                Use MCP tools when they help. After code changes, call VerifyBuild on the workspace root.
                """),
            new(ChatRole.User, request.Prompt),
        };

        var options = new ChatOptions { Tools = [.. enabled] };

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

    private async Task<string?> TryBootstrapPhaseAsync(
        IList<McpClientTool> tools,
        string workspacePath,
        RunTaskRequest request,
        CancellationToken cancellationToken)
    {
        var match = PhaseMap.FirstOrDefault(p => request.PipelineName.StartsWith(p.PipelinePrefix, StringComparison.OrdinalIgnoreCase));
        if (string.IsNullOrEmpty(match.ToolName))
        {
            return null;
        }

        var phaseTool = tools.FirstOrDefault(t => t.Name.Equals(match.ToolName, StringComparison.OrdinalIgnoreCase));
        if (phaseTool is null)
        {
            return null;
        }

        var args = BuildPhaseToolArguments(match.ToolName, workspacePath, request.Prompt);
        await BroadcastAsync("tool", $"Bootstrap {match.ToolName}", cancellationToken, match.ToolName);
        var playbook = await phaseTool.InvokeAsync(new AIFunctionArguments(args), cancellationToken);
        await BroadcastAsync("log", "Phase bootstrap playbook loaded (truncated in log).", cancellationToken, match.ToolName);
        return Truncate(playbook?.ToString() ?? string.Empty, 12000);
    }

    private static Dictionary<string, object?> BuildPhaseToolArguments(string toolName, string workspacePath, string prompt)
    {
        return toolName switch
        {
            "Phase1_StartResearch" => new Dictionary<string, object?>
            {
                ["workspacePath"] = workspacePath,
                ["featureIdea"] = prompt,
                ["constitutionId"] = null,
                ["saveSpecMarkdown"] = null,
                ["featureSlug"] = null,
            },
            "Phase4_InitBranch" => new Dictionary<string, object?>
            {
                ["workspacePath"] = workspacePath,
                ["branchName"] = ExtractBranchName(prompt) ?? "development/001-feature",
            },
            "Phase6_ExecuteSprint" => new Dictionary<string, object?>
            {
                ["workspacePath"] = workspacePath,
                ["sprintNumber"] = ExtractSprintNumber(prompt) ?? 1,
                ["runVerifyBuild"] = prompt.Contains("verify", StringComparison.OrdinalIgnoreCase),
            },
            "Phase8_PrepareRelease" => new Dictionary<string, object?>
            {
                ["workspacePath"] = workspacePath,
                ["readmeAddition"] = prompt,
                ["prTldrMarkdown"] = null,
            },
            _ => new Dictionary<string, object?> { ["workspacePath"] = workspacePath },
        };
    }

    private static string? ExtractBranchName(string prompt)
    {
        var match = Regex.Match(prompt, @"branch[:\s]+([^\s]+)", RegexOptions.IgnoreCase);
        return match.Success ? match.Groups[1].Value : null;
    }

    private static int? ExtractSprintNumber(string prompt)
    {
        var match = Regex.Match(prompt, @"sprint\s*(\d+)", RegexOptions.IgnoreCase);
        return match.Success && int.TryParse(match.Groups[1].Value, out var n) ? n : null;
    }

    private async Task<string> LoadLightStandardsAsync(
        IList<McpClientTool> tools,
        string workspacePath,
        CancellationToken cancellationToken)
    {
        var standardsTool = tools.FirstOrDefault(tool => tool.Name.Equals("GetStandards", StringComparison.OrdinalIgnoreCase));
        if (standardsTool is null)
        {
            return "Standards tool unavailable.";
        }

        return await InvokeToolAsync(
            standardsTool,
            new Dictionary<string, object?> { ["workspacePath"] = workspacePath },
            cancellationToken);
    }

    private string ResolveRecommendedModel(string workspacePath, string pipelineName)
    {
        var phase = PhaseMap.FirstOrDefault(p => pipelineName.StartsWith(p.PipelinePrefix, StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrEmpty(phase.DefaultModel))
        {
            return phase.DefaultModel;
        }

        try
        {
            var checklistPath = Path.Combine(workspacePath, ".dev-hub", "phases", "02-checklist.json");
            if (!File.Exists(checklistPath))
            {
                return configuration["XAI_MODEL"] ?? Environment.GetEnvironmentVariable("XAI_MODEL") ?? "grok-4.7";
            }

            using var doc = JsonDocument.Parse(File.ReadAllText(checklistPath));
            if (doc.RootElement.TryGetProperty("recommendedModel", out var models))
            {
                var keys = models.EnumerateObject().Select(p => p.Name).OrderByDescending(int.Parse).ToList();
                if (keys.Count > 0 && models.TryGetProperty(keys[0], out var model))
                {
                    return model.GetString() ?? "grok-4.7";
                }
            }
        }
        catch (Exception ex)
        {
            logger.LogDebug(ex, "Could not read phase checklist for model routing.");
        }

        return configuration["XAI_MODEL"] ?? Environment.GetEnvironmentVariable("XAI_MODEL") ?? "grok-4.7";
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
        await hub.Clients.All.SendAsync("agentEvent", new AgentEvent(kind, message, DateTimeOffset.UtcNow, toolName), cancellationToken);
    }

    private static string Truncate(string? value, int max)
    {
        if (string.IsNullOrWhiteSpace(value)) return string.Empty;
        return value.Length <= max ? value : value[..max] + "…";
    }

    private static string Trim(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return "(empty)";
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