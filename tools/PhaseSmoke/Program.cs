using Hub.McpServer.Tools;

var workspace = args.Length > 0
    ? args[0]
    : Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "workspaces", "sample-workspace"));

Environment.SetEnvironmentVariable("DEV_HUB_STANDARDS_ROOT", Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "standards")));

var phases = new PhaseWorkflowTools();
using var cts = new CancellationTokenSource();
var token = cts.Token;

async Task Step(string name, Func<Task<string>> action)
{
    Console.WriteLine("=== " + name + " ===");
    var result = await action();
    Console.WriteLine(result.Length > 600 ? result[..600] + "..." : result);
    Console.WriteLine();
}

await Step("Phase1", () => phases.Phase1_StartResearch(workspace, "Add NOTES.md with Dev Hub tips", "dotnet-service", null, "smoke-notes", token));
await Step("Phase2", () => phases.Phase2_OptimizeAndStage(workspace, token));
await Step("Phase3", () => phases.Phase3_PlanSprints(workspace, token));
await Step("Phase4", () => phases.Phase4_InitBranch(workspace, "development/001-smoke-notes", token));
await File.WriteAllTextAsync(Path.Combine(workspace, "NOTES.md"), "# Notes\n\nSmoke test feature.\n", token);
await Step("Phase5", () => phases.Phase5_ReviewPlanAndScaffold(workspace, token));
await Step("Phase6", () => phases.Phase6_ExecuteSprint(workspace, 2, true, token));
await Step("Phase7", () => phases.Phase7_EndToEndVerify(workspace, token));
await Step("Phase8", () => phases.Phase8_PrepareRelease(workspace, "Added NOTES.md via phase smoke test.", null, token));

Console.WriteLine("Smoke complete. Artifacts in " + Path.Combine(workspace, ".dev-hub", "phases"));
