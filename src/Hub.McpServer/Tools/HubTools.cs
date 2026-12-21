using System.ComponentModel;
using System.Diagnostics;
using System.Text;
using ModelContextProtocol.Server;

namespace Hub.McpServer.Tools;

[McpServerToolType]
public sealed class HubTools
{
    private const string StandardsPath = "/srv/dev-hub/standards/STACK.md";

    [McpServerTool(Name = "GetStandards"), Description("Reads and returns the Dev Hub coding standards from STACK.md.")]
    public async Task<string> GetStandards(CancellationToken cancellationToken)
    {
        if (!File.Exists(StandardsPath))
        {
            return $"Standards file not found: {StandardsPath}";
        }

        return await File.ReadAllTextAsync(StandardsPath, cancellationToken);
    }

    [McpServerTool(Name = "VerifyBuild"), Description("Builds a .NET project/solution or Angular app and returns BUILD SUCCEEDED or concise compiler errors.")]
    public async Task<string> VerifyBuild(
        [Description("Absolute path to a .csproj, .sln, .slnx, or Angular project directory.")] string targetPath,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(targetPath))
        {
            return "targetPath is required.";
        }

        var fullPath = Path.GetFullPath(targetPath);
        if (!File.Exists(fullPath) && !Directory.Exists(fullPath))
        {
            return $"Path not found: {fullPath}";
        }

        if (TryResolveDotNetTarget(fullPath, out var dotnetTarget))
        {
            return await RunBuildAsync("dotnet", ["build", dotnetTarget, "--nologo", "-v", "quiet"], Path.GetDirectoryName(dotnetTarget)!, cancellationToken);
        }

        if (TryResolveAngularDirectory(fullPath, out var angularDir))
        {
            return await RunBuildAsync("npm", ["run", "build"], angularDir, cancellationToken);
        }

        return $"No .NET project/solution or Angular app found at {fullPath}.";
    }

    private static bool TryResolveDotNetTarget(string fullPath, out string target)
    {
        target = fullPath;

        if (File.Exists(fullPath) && IsDotNetTarget(fullPath))
        {
            return true;
        }

        if (!Directory.Exists(fullPath))
        {
            return false;
        }

        var solution = Directory.EnumerateFiles(fullPath, "*.sln")
            .Concat(Directory.EnumerateFiles(fullPath, "*.slnx"))
            .FirstOrDefault();
        if (solution is not null)
        {
            target = solution;
            return true;
        }

        var project = Directory.EnumerateFiles(fullPath, "*.csproj").FirstOrDefault();
        if (project is not null)
        {
            target = project;
            return true;
        }

        return false;
    }

    private static bool IsDotNetTarget(string path) =>
        path.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase)
        || path.EndsWith(".sln", StringComparison.OrdinalIgnoreCase)
        || path.EndsWith(".slnx", StringComparison.OrdinalIgnoreCase);

    private static bool TryResolveAngularDirectory(string fullPath, out string directory)
    {
        directory = Directory.Exists(fullPath) ? fullPath : Path.GetDirectoryName(fullPath) ?? fullPath;
        return File.Exists(Path.Combine(directory, "angular.json"))
            || File.Exists(Path.Combine(directory, "package.json"));
    }

    private static async Task<string> RunBuildAsync(
        string fileName,
        IReadOnlyList<string> arguments,
        string workingDirectory,
        CancellationToken cancellationToken)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = fileName,
            WorkingDirectory = workingDirectory,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };

        foreach (var argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        using var process = new Process { StartInfo = startInfo };
        var output = new StringBuilder();

        process.OutputDataReceived += (_, e) =>
        {
            if (e.Data is not null)
            {
                output.AppendLine(e.Data);
            }
        };
        process.ErrorDataReceived += (_, e) =>
        {
            if (e.Data is not null)
            {
                output.AppendLine(e.Data);
            }
        };

        process.Start();
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
        await process.WaitForExitAsync(cancellationToken);

        if (process.ExitCode == 0)
        {
            return "BUILD SUCCEEDED";
        }

        var errors = output
            .ToString()
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(IsCompilerError)
            .Take(40)
            .ToArray();

        return errors.Length == 0
            ? $"BUILD FAILED (exit {process.ExitCode})"
            : string.Join('\n', errors);
    }

    private static bool IsCompilerError(string line) =>
        line.Contains("error", StringComparison.OrdinalIgnoreCase)
        || line.Contains("ERROR", StringComparison.Ordinal)
        || line.Contains(": error ", StringComparison.OrdinalIgnoreCase);
}
