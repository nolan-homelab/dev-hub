using System.Text.Json;
using System.Text.Json.Serialization;

namespace Hub.McpServer.Tools;

public sealed class PhaseState
{
    public int ActivePhase { get; set; } = 1;

    public string? ConstitutionId { get; set; }

    public string? FeatureSlug { get; set; }

    public string? BranchName { get; set; }

    public string? E2eStatus { get; set; }

    public Dictionary<string, string> SprintStatus { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}

public static class PhaseArtifacts
{
    public const string PhasesFolder = ".dev-hub/phases";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public static string GetPhasesDirectory(string workspacePath) =>
        Path.Combine(Path.GetFullPath(workspacePath), ".dev-hub", "phases");

    public static void EnsurePhasesDirectory(string workspacePath) =>
        Directory.CreateDirectory(GetPhasesDirectory(workspacePath));

    public static string PathFor(string workspacePath, string fileName) =>
        Path.Combine(GetPhasesDirectory(workspacePath), fileName);

    public static async Task<PhaseState> ReadStateAsync(string workspacePath, CancellationToken cancellationToken)
    {
        var path = PathFor(workspacePath, "state.json");
        if (!File.Exists(path))
        {
            return new PhaseState();
        }

        await using var stream = File.OpenRead(path);
        return await JsonSerializer.DeserializeAsync<PhaseState>(stream, JsonOptions, cancellationToken)
            ?? new PhaseState();
    }

    public static async Task WriteStateAsync(string workspacePath, PhaseState state, CancellationToken cancellationToken)
    {
        EnsurePhasesDirectory(workspacePath);
        await File.WriteAllTextAsync(
            PathFor(workspacePath, "state.json"),
            JsonSerializer.Serialize(state, JsonOptions),
            cancellationToken);
    }

    public static async Task<string?> ReadTextIfExistsAsync(
        string workspacePath,
        string fileName,
        CancellationToken cancellationToken)
    {
        var path = PathFor(workspacePath, fileName);
        return File.Exists(path) ? await File.ReadAllTextAsync(path, cancellationToken) : null;
    }

    public static async Task WriteTextAsync(
        string workspacePath,
        string fileName,
        string content,
        CancellationToken cancellationToken)
    {
        EnsurePhasesDirectory(workspacePath);
        await File.WriteAllTextAsync(PathFor(workspacePath, fileName), content, cancellationToken);
    }

    public static void ValidateWorkspace(string workspacePath)
    {
        var full = Path.GetFullPath(workspacePath);
        if (!Directory.Exists(full))
        {
            throw new DirectoryNotFoundException($"Workspace not found: {full}");
        }
    }


    public static async Task WriteJsonAsync(
        string workspacePath,
        string fileName,
        object value,
        CancellationToken cancellationToken)
    {
        EnsurePhasesDirectory(workspacePath);
        var json = JsonSerializer.Serialize(value, JsonOptions);
        await File.WriteAllTextAsync(PathFor(workspacePath, fileName), json, cancellationToken);
    }
    public static int EstimateTokensFromText(string? text) =>
        string.IsNullOrEmpty(text) ? 0 : Math.Max(1, text.Length / 4);

    public static async Task<int> EstimateTokensForFilesAsync(
        string workspacePath,
        IEnumerable<string> fileNames,
        CancellationToken cancellationToken)
    {
        var total = 0;
        foreach (var fileName in fileNames)
        {
            var content = await ReadTextIfExistsAsync(workspacePath, fileName, cancellationToken);
            total += EstimateTokensFromText(content);
        }

        return total;
    }

    /// <summary>
    /// Returns non-empty porcelain output when changes outside ephemeral <c>.dev-hub/</c> exist.
    /// </summary>
    public static string GetBlockingGitStatus(string gitPorcelainOutput)
    {
        if (string.IsNullOrWhiteSpace(gitPorcelainOutput))
        {
            return string.Empty;
        }

        var blocking = gitPorcelainOutput
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(line => !IsDevHubEphemeralPath(line))
            .ToArray();

        return blocking.Length == 0 ? string.Empty : string.Join('\n', blocking);
    }

    private static bool IsDevHubEphemeralPath(string porcelainLine)
    {
        var path = porcelainLine.Length > 3 ? porcelainLine[3..].Trim() : porcelainLine.Trim();
        path = path.Replace('\\', '/');
        return path.StartsWith(".dev-hub/", StringComparison.OrdinalIgnoreCase)
            || path.Equals(".dev-hub", StringComparison.OrdinalIgnoreCase);
    }
}
