namespace Hub.Api.Models;

public sealed record RunTaskRequest(
    string WorkspacePath,
    string PipelineName,
    string Prompt,
    IReadOnlyList<string>? EnabledTools = null);

public sealed record RunTaskResponse(
    string Status,
    string Message,
    string? Result = null);

public sealed record AgentEvent(
    string Kind,
    string Message,
    DateTimeOffset Timestamp,
    string? ToolName = null);

public sealed record WorkspaceInfo(string Name, string Path);

public sealed record WorkspaceDiff(string WorkspacePath, string Diff, bool HasChanges);

public sealed record BuildStatus(string WorkspacePath, string Status, string Detail);
