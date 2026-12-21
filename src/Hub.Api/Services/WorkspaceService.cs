using System.Diagnostics;
using System.Text;
using System.Text.Json;
using Hub.Api.Models;

namespace Hub.Api.Services;

public sealed class WorkspaceService(IConfiguration configuration)
{
    public string WorkspacesRoot =>
        configuration["DevHub:WorkspacesRoot"] ?? "/srv/dev-hub/workspaces";

    public IReadOnlyList<WorkspaceInfo> ListWorkspaces()
    {
        Directory.CreateDirectory(WorkspacesRoot);

        return Directory.EnumerateDirectories(WorkspacesRoot)
            .Select(path => new WorkspaceInfo(Path.GetFileName(path), path))
            .OrderBy(workspace => workspace.Name, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    public PhaseRoutingInfo? GetPhaseRouting(string workspacePath)
    {
        var fullPath = ResolveWorkspace(workspacePath);
        var checklistPath = Path.Combine(fullPath, ".dev-hub", "phases", "02-checklist.json");
        if (!File.Exists(checklistPath))
        {
            return null;
        }

        using var doc = JsonDocument.Parse(File.ReadAllText(checklistPath));
        var root = doc.RootElement;
        Dictionary<string, string>? models = null;
        if (root.TryGetProperty("recommendedModel", out var modelElement))
        {
            models = modelElement.EnumerateObject()
                .ToDictionary(p => p.Name, p => p.Value.GetString() ?? string.Empty, StringComparer.Ordinal);
        }

        return new PhaseRoutingInfo(fullPath, root.TryGetProperty("stagingComplete", out var staged) && staged.GetBoolean(), models);
    }

    public async Task<WorkspaceDiff> GetDiffAsync(string workspacePath, CancellationToken cancellationToken)
    {
        var fullPath = ResolveWorkspace(workspacePath);
        var staged = await RunGitAsync(fullPath, ["diff", "--cached"], cancellationToken);
        var unstaged = string.IsNullOrWhiteSpace(staged)
            ? await RunGitAsync(fullPath, ["diff"], cancellationToken)
            : staged;

        return new WorkspaceDiff(fullPath, unstaged, !string.IsNullOrWhiteSpace(unstaged));
    }

    public string ResolveWorkspace(string workspacePath)
    {
        if (string.IsNullOrWhiteSpace(workspacePath))
        {
            throw new ArgumentException("workspacePath is required.", nameof(workspacePath));
        }

        var fullPath = Path.GetFullPath(workspacePath);
        if (!Directory.Exists(fullPath))
        {
            throw new DirectoryNotFoundException($"Workspace not found: {fullPath}");
        }

        return fullPath;
    }

    private static async Task<string> RunGitAsync(string workingDirectory, IReadOnlyList<string> arguments, CancellationToken cancellationToken)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = "git",
            WorkingDirectory = workingDirectory,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };

        foreach (var argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        using var process = Process.Start(startInfo);
        if (process is null)
        {
            return string.Empty;
        }

        var output = new StringBuilder();
        output.Append(await process.StandardOutput.ReadToEndAsync(cancellationToken));
        await process.WaitForExitAsync(cancellationToken);
        return output.ToString();
    }
}

public sealed record PhaseRoutingInfo(string WorkspacePath, bool StagingComplete, IReadOnlyDictionary<string, string>? RecommendedModel);