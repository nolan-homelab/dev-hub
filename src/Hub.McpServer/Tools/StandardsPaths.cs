namespace Hub.McpServer.Tools;

public static class StandardsPaths
{
    public const string StackFileName = "STACK.md";

    public static string ResolveStandardsRoot()
    {
        var env = Environment.GetEnvironmentVariable("DEV_HUB_STANDARDS_ROOT");
        if (!string.IsNullOrWhiteSpace(env))
        {
            var fromEnv = Path.GetFullPath(env.Trim());
            if (File.Exists(Path.Combine(fromEnv, StackFileName)))
            {
                return fromEnv;
            }
        }

        foreach (var start in CandidateStartDirectories())
        {
            var found = WalkUpForStandards(start);
            if (found is not null)
            {
                return found;
            }
        }

        throw new DirectoryNotFoundException(
            "Could not locate standards/STACK.md. Set DEV_HUB_STANDARDS_ROOT or run from the dev-hub repository.");
    }

    public static string StackPath => Path.Combine(ResolveStandardsRoot(), StackFileName);

    public static string Combine(params string[] relativeParts) =>
        Path.Combine(ResolveStandardsRoot(), Path.Combine(relativeParts));

    public static async Task<string> ReadRelativeAsync(string relativePath, CancellationToken cancellationToken)
    {
        var full = Combine(relativePath);
        if (!File.Exists(full))
        {
            throw new FileNotFoundException($"Standards file not found: {relativePath}", full);
        }

        return await File.ReadAllTextAsync(full, cancellationToken);
    }

    private static IEnumerable<string> CandidateStartDirectories()
    {
        yield return AppContext.BaseDirectory;

        var current = Directory.GetCurrentDirectory();
        if (!string.IsNullOrWhiteSpace(current))
        {
            yield return current;
        }
    }

    private static string? WalkUpForStandards(string startDirectory)
    {
        var directory = new DirectoryInfo(Path.GetFullPath(startDirectory));
        for (var i = 0; i < 12 && directory is not null; i++)
        {
            var stackFile = Path.Combine(directory.FullName, "standards", StackFileName);
            if (File.Exists(stackFile))
            {
                return Path.Combine(directory.FullName, "standards");
            }

            directory = directory.Parent;
        }

        return null;
    }
}