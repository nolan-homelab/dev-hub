using System.Diagnostics;
using System.Text;

namespace Hub.McpServer.Tools;

public static class BuildVerification
{
    public static async Task<string> VerifyAsync(string targetPath, CancellationToken cancellationToken)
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
            return await RunBuildAsync(
                "dotnet",
                ["build", dotnetTarget, "--nologo", "-v", "quiet"],
                Path.GetDirectoryName(dotnetTarget)!,
                cancellationToken);
        }

        if (TryResolveAngularDirectory(fullPath, out var angularDir))
        {
            return await RunBuildAsync("npm", ["run", "build"], angularDir, cancellationToken);
        }

        return $"No .NET project/solution or Angular app found at {fullPath}.";
    }

    private static async Task<string> RunBuildAsync(
        string fileName,
        IReadOnlyList<string> arguments,
        string workingDirectory,
        CancellationToken cancellationToken)
    {
        var result = await ProcessRunner.RunAsync(fileName, arguments, workingDirectory, cancellationToken);
        if (result.Succeeded)
        {
            return "BUILD SUCCEEDED";
        }

        var errors = result.Output
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(IsCompilerError)
            .Take(40)
            .ToArray();

        return errors.Length == 0
            ? $"BUILD FAILED (exit {result.ExitCode})"
            : string.Join('\n', errors);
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

    private static bool IsCompilerError(string line) =>
        line.Contains("error", StringComparison.OrdinalIgnoreCase)
        || line.Contains(": error ", StringComparison.OrdinalIgnoreCase);
}
