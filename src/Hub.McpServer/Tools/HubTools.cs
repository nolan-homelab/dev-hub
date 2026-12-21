using System.ComponentModel;
using System.Text;
using System.Text.Json;
using ModelContextProtocol.Server;

namespace Hub.McpServer.Tools;

[McpServerToolType]
public sealed class HubTools
{
    [McpServerTool(Name = "GetStandards"), Description("Reads STACK.md and optional active constitution from workspace phase state.")]
    public async Task<string> GetStandards(
        [Description("Optional workspace path to load constitution from .dev-hub/phases/state.json.")] string? workspacePath,
        CancellationToken cancellationToken)
    {
        try
        {
            var stack = await StandardsPaths.ReadRelativeAsync(StandardsPaths.StackFileName, cancellationToken);
            var builder = new StringBuilder();
            builder.AppendLine(stack);
            if (!string.IsNullOrWhiteSpace(workspacePath))
            {
                var state = await PhaseArtifacts.ReadStateAsync(workspacePath, cancellationToken);
                if (!string.IsNullOrWhiteSpace(state.ConstitutionId))
                {
                    var constitution = await ResolveConstitutionTextAsync(state.ConstitutionId, cancellationToken);
                    if (constitution is not null)
                    {
                        builder.AppendLine();
                        builder.AppendLine("---");
                        builder.AppendLine(constitution);
                    }
                }
            }

            return builder.ToString();
        }
        catch (Exception ex)
        {
            return "Standards unavailable: " + ex.Message;
        }
    }

    [McpServerTool(Name = "VerifyBuild"), Description("Builds a .NET project/solution or Angular app and returns BUILD SUCCEEDED or concise compiler errors.")]
    public Task<string> VerifyBuild(
        [Description("Absolute path to a .csproj, .sln, .slnx, or Angular project directory.")] string targetPath,
        CancellationToken cancellationToken) =>
        BuildVerification.VerifyAsync(targetPath, cancellationToken);

    internal static async Task<string?> ResolveConstitutionTextAsync(string constitutionId, CancellationToken cancellationToken)
    {
        var manifestPath = StandardsPaths.Combine("constitutions", "manifest.json");
        if (!File.Exists(manifestPath)) return null;
        await using var stream = File.OpenRead(manifestPath);
        using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
        if (!doc.RootElement.TryGetProperty("constitutions", out var list)) return null;
        foreach (var entry in list.EnumerateArray())
        {
            if (!entry.TryGetProperty("id", out var idProp)) continue;
            if (!string.Equals(idProp.GetString(), constitutionId, StringComparison.OrdinalIgnoreCase)) continue;
            if (!entry.TryGetProperty("path", out var pathProp)) continue;
            var relative = pathProp.GetString();
            if (string.IsNullOrWhiteSpace(relative)) continue;
            return await StandardsPaths.ReadRelativeAsync(relative.Replace('\\', '/'), cancellationToken);
        }
        return null;
    }
}