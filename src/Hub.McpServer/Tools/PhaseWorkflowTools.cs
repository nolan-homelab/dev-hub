using System.ComponentModel;
using System.Text;
using System.Text.RegularExpressions;
using ModelContextProtocol.Server;

namespace Hub.McpServer.Tools;

[McpServerToolType]
public sealed class PhaseWorkflowTools
{
    [McpServerTool(Name = "Phase1_StartResearch")]
    public async Task<string> Phase1_StartResearch(
        [Description("Absolute workspace path.")] string workspacePath,
        [Description("Feature idea or requirements summary.")] string featureIdea,
        [Description("Constitution id from manifest.json.")] string? constitutionId,
        [Description("Optional full 01-spec.md markdown to persist.")] string? saveSpecMarkdown,
        [Description("Optional URL-safe feature slug.")] string? featureSlug,
        CancellationToken cancellationToken)
    {
        PhaseArtifacts.ValidateWorkspace(workspacePath);
        PhaseArtifacts.EnsurePhasesDirectory(workspacePath);

        var manifest = await StandardsPaths.ReadRelativeAsync("constitutions/manifest.json", cancellationToken);
        var researcher = await StandardsPaths.ReadRelativeAsync("skills/researcher.md", cancellationToken);
        var buddy = await StandardsPaths.ReadRelativeAsync("skills/buddy.md", cancellationToken);
        var decision = await StandardsPaths.ReadRelativeAsync("governance/decision-guide.md", cancellationToken);
        var aiUsage = await StandardsPaths.ReadRelativeAsync("governance/ai-usage.md", cancellationToken);
        var playbook = await StandardsPaths.ReadRelativeAsync("prompts/phase1-research.md", cancellationToken);

        var state = await PhaseArtifacts.ReadStateAsync(workspacePath, cancellationToken);
        state.ActivePhase = 1;
        state.ConstitutionId = constitutionId ?? state.ConstitutionId ?? "dotnet-service";
        state.FeatureSlug = featureSlug ?? state.FeatureSlug ?? Slugify(featureIdea);

        if (!string.IsNullOrWhiteSpace(saveSpecMarkdown))
        {
            await PhaseArtifacts.WriteTextAsync(workspacePath, "01-spec.md", saveSpecMarkdown.Trim(), cancellationToken);
        }
        else if (!File.Exists(PhaseArtifacts.PathFor(workspacePath, "01-spec.md")))
        {
            var template = await StandardsPaths.ReadRelativeAsync("templates/01-spec.template.md", cancellationToken);
            var draft = "# Feature spec: " + (state.FeatureSlug ?? "feature") + "\n\n**Idea:** " + featureIdea.Trim() + "\n\n" + template;
            draft = draft.Replace("<id from manifest.json>", state.ConstitutionId ?? "dotnet-service", StringComparison.Ordinal);
            draft = draft.Replace("<name>", state.FeatureSlug ?? "feature", StringComparison.Ordinal);
            await PhaseArtifacts.WriteTextAsync(workspacePath, "01-spec.md", draft, cancellationToken);
        }

        if (!File.Exists(PhaseArtifacts.PathFor(workspacePath, "decisions.md")))
        {
            var decisionsTemplate = await StandardsPaths.ReadRelativeAsync("templates/decisions.template.md", cancellationToken);
            await PhaseArtifacts.WriteTextAsync(workspacePath, "decisions.md", decisionsTemplate, cancellationToken);
        }

        await PhaseArtifacts.WriteStateAsync(workspacePath, state, cancellationToken);

        return "PHASE 1 — Research (recommended model: grok-4.7)\n\n" + playbook + "\n\n--- manifest.json ---\n" + manifest
            + "\n\n--- researcher.md ---\n" + researcher + "\n\n--- buddy.md ---\n" + buddy
            + "\n\n--- governance ---\n" + decision + "\n" + aiUsage + "\n\nFeature idea: " + featureIdea
            + "\nConstitution: " + state.ConstitutionId + "\nConverse using buddy rules; when spec is final, call again with saveSpecMarkdown.";
    }
    [McpServerTool(Name = "Phase5_ReviewPlanAndScaffold")]
    public async Task<string> Phase5_ReviewPlanAndScaffold(
        [Description("Absolute workspace path.")] string workspacePath,
        CancellationToken cancellationToken)
    {
        PhaseArtifacts.ValidateWorkspace(workspacePath);
        var workspace = Path.GetFullPath(workspacePath);
        _ = await PhaseArtifacts.ReadTextIfExistsAsync(workspacePath, "03-sprints.md", cancellationToken)
            ?? throw new InvalidOperationException("03-sprints.md is missing.");
        var state = await PhaseArtifacts.ReadStateAsync(workspacePath, cancellationToken);
        var reviewer = await StandardsPaths.ReadRelativeAsync("skills/reviewer.md", cancellationToken);
        var constitution = await LoadConstitutionAsync(state.ConstitutionId, cancellationToken)
            ?? await StandardsPaths.ReadRelativeAsync("STACK.md", cancellationToken);

        var diff = await ProcessRunner.RunAsync("git", new[] { "diff", "--stat" }, workspace, cancellationToken);
        if (string.IsNullOrWhiteSpace(diff.Output.Trim()))
        {
            diff = await ProcessRunner.RunAsync("git", new[] { "diff", "--stat", "HEAD" }, workspace, cancellationToken);
        }

        var report = new StringBuilder();
        report.AppendLine("# Phase 5 review");
        report.AppendLine("**Verdict:** PENDING — agent should confirm Blocking/Should-fix/Nit");
        report.AppendLine("**Constitution:** " + (state.ConstitutionId ?? "(unset)"));
        report.AppendLine();
        report.AppendLine("## Diff stat");
        report.AppendLine(string.IsNullOrWhiteSpace(diff.Output) ? "(no diff)" : diff.Output.Trim());
        report.AppendLine();
        report.AppendLine("## Blocking");
        report.AppendLine("- Verify sprint 1 scaffold matches constitution and STACK.");
        report.AppendLine();
        report.AppendLine("## Should fix");
        report.AppendLine("- none");
        report.AppendLine();
        report.AppendLine("## Nit");
        report.AppendLine("- none");
        report.AppendLine();
        report.AppendLine("## Reviewer skill");
        report.AppendLine(reviewer);
        report.AppendLine();
        report.AppendLine("## Constitution excerpt");
        report.AppendLine(Truncate(constitution, 2500));

        await PhaseArtifacts.WriteTextAsync(workspacePath, "05-review.md", report.ToString(), cancellationToken);
        state.ActivePhase = 5;
        await PhaseArtifacts.WriteStateAsync(workspacePath, state, cancellationToken);
        var playbook = await StandardsPaths.ReadRelativeAsync("prompts/phase5-review.md", cancellationToken);
        return "PHASE 5 complete. Wrote 05-review.md.\n" + playbook;
    }

    [McpServerTool(Name = "Phase6_ExecuteSprint")]
    public async Task<string> Phase6_ExecuteSprint(
        [Description("Absolute workspace path.")] string workspacePath,
        [Description("Sprint number (1-based).")] int sprintNumber,
        [Description("Run VerifyBuild after implementation.")] bool runVerifyBuild,
        CancellationToken cancellationToken)
    {
        PhaseArtifacts.ValidateWorkspace(workspacePath);
        var workspace = Path.GetFullPath(workspacePath);
        var sprints = await PhaseArtifacts.ReadTextIfExistsAsync(workspacePath, "03-sprints.md", cancellationToken)
            ?? throw new InvalidOperationException("03-sprints.md is missing.");
        var section = ExtractSprintSection(sprints, sprintNumber)
            ?? throw new InvalidOperationException("Sprint section not found in 03-sprints.md.");

        var state = await PhaseArtifacts.ReadStateAsync(workspacePath, cancellationToken);
        var stack = await StandardsPaths.ReadRelativeAsync("STACK.md", cancellationToken);
        var constitution = await LoadConstitutionAsync(state.ConstitutionId, cancellationToken) ?? stack;

        var builder = new StringBuilder();
        builder.AppendLine("PHASE 6 — Sprint " + sprintNumber + " (recommended model: composer-2.5)");
        builder.AppendLine("Implement tasks below, then call again with runVerifyBuild=true.");
        builder.AppendLine();
        builder.AppendLine(section);
        builder.AppendLine();
        builder.AppendLine("--- STACK.md ---");
        builder.AppendLine(stack);
        builder.AppendLine();
        builder.AppendLine("--- constitution ---");
        builder.AppendLine(Truncate(constitution, 2000));

        if (runVerifyBuild)
        {
            var buildPath = ResolveBuildRoot(workspace);
            var buildResult = await BuildVerification.VerifyAsync(buildPath, cancellationToken);
            builder.AppendLine();
            builder.AppendLine("--- VerifyBuild ---");
            builder.AppendLine(buildResult);
            state.SprintStatus["sprint-" + sprintNumber] = buildResult.StartsWith("BUILD SUCCEEDED", StringComparison.Ordinal)
                ? "verified" : "failed";
            state.ActivePhase = 6;
            await PhaseArtifacts.WriteStateAsync(workspacePath, state, cancellationToken);
        }

        return builder.ToString();
    }
    [McpServerTool(Name = "Phase2_OptimizeAndStage")]
    public async Task<string> Phase2_OptimizeAndStage(
        [Description("Absolute workspace path.")] string workspacePath,
        CancellationToken cancellationToken)
    {
        PhaseArtifacts.ValidateWorkspace(workspacePath);
        var spec = await PhaseArtifacts.ReadTextIfExistsAsync(workspacePath, "01-spec.md", cancellationToken)
            ?? throw new InvalidOperationException("01-spec.md is missing. Run Phase1 first.");

        var edgeCases = AuditEdgeCases(spec);
        var tokensSpec = PhaseArtifacts.EstimateTokensFromText(spec);
        var decisionsText = await PhaseArtifacts.ReadTextIfExistsAsync(workspacePath, "decisions.md", cancellationToken);
        var tokensDecisions = PhaseArtifacts.EstimateTokensFromText(decisionsText);

        var checklist = new
        {
            stagingComplete = true,
            loadOnly = new Dictionary<string, string[]>
            {
                ["3"] = new[] { "01-spec.md", "02-checklist.json", "state.json" },
                ["5"] = new[] { "03-sprints.md", "05-review.md", "state.json" },
                ["6"] = new[] { "03-sprints.md", "state.json" },
                ["7"] = new[] { "03-sprints.md", "07-e2e-report.md" },
                ["8"] = new[] { "07-e2e-report.md", "08-pr-tldr.md" },
            },
            recommendedModel = new Dictionary<string, string>
            {
                ["1"] = "grok-4.7", ["2"] = "grok-4.7", ["3"] = "grok-4.7",
                ["4"] = "composer-2.5", ["5"] = "grok-4.7", ["6"] = "composer-2.5",
                ["7"] = "grok-4.7", ["8"] = "composer-2.5",
            },
            edgeCasesAudited = edgeCases,
            estimatedTokens = new Dictionary<string, int>
            {
                ["01-spec.md"] = tokensSpec,
                ["decisions.md"] = tokensDecisions,
                ["totalBeforeSprints"] = tokensSpec + tokensDecisions,
            },
            openQuestions = ExtractOpenQuestions(spec),
        };

        await PhaseArtifacts.WriteJsonAsync(workspacePath, "02-checklist.json", checklist, cancellationToken);
        var state = await PhaseArtifacts.ReadStateAsync(workspacePath, cancellationToken);
        state.ActivePhase = 2;
        await PhaseArtifacts.WriteStateAsync(workspacePath, state, cancellationToken);

        var playbook = await StandardsPaths.ReadRelativeAsync("prompts/phase2-checklist.md", cancellationToken);
        return "PHASE 2 complete. Wrote 02-checklist.json.\n\n" + playbook + "\n\nEdge cases: " + string.Join("; ", edgeCases);
    }

    [McpServerTool(Name = "Phase3_PlanSprints")]
    public async Task<string> Phase3_PlanSprints(
        [Description("Absolute workspace path.")] string workspacePath,
        CancellationToken cancellationToken)
    {
        PhaseArtifacts.ValidateWorkspace(workspacePath);
        var spec = await PhaseArtifacts.ReadTextIfExistsAsync(workspacePath, "01-spec.md", cancellationToken)
            ?? throw new InvalidOperationException("01-spec.md is missing.");
        var state = await PhaseArtifacts.ReadStateAsync(workspacePath, cancellationToken);
        var title = state.FeatureSlug ?? "feature";
        var sprints = GenerateSprintsMarkdown(title, spec);
        await PhaseArtifacts.WriteTextAsync(workspacePath, "03-sprints.md", sprints, cancellationToken);
        state.ActivePhase = 3;
        await PhaseArtifacts.WriteStateAsync(workspacePath, state, cancellationToken);
        var playbook = await StandardsPaths.ReadRelativeAsync("prompts/phase3-sprints.md", cancellationToken);
        var preview = sprints.Length <= 1500 ? sprints : sprints[..1500] + "…";
        return "PHASE 3 complete. Wrote 03-sprints.md.\n\n" + playbook + "\n\n--- preview ---\n" + preview;
    }

    [McpServerTool(Name = "Phase4_InitBranch")]
    public async Task<string> Phase4_InitBranch(
        [Description("Absolute workspace path.")] string workspacePath,
        [Description("New git branch name.")] string branchName,
        CancellationToken cancellationToken)
    {
        PhaseArtifacts.ValidateWorkspace(workspacePath);
        var workspace = Path.GetFullPath(workspacePath);
        await EnsureGitRepositoryAsync(workspace, cancellationToken);
        var status = await ProcessRunner.RunAsync("git", new[] { "status", "--porcelain" }, workspace, cancellationToken);
        var blocking = PhaseArtifacts.GetBlockingGitStatus(status.Output);
        if (!string.IsNullOrWhiteSpace(blocking))
        {
            return "BLOCKED: Working tree is dirty. Commit or stash changes before Phase4.\n" + blocking;
        }

        var checkout = await ProcessRunner.RunAsync("git", new[] { "checkout", "-b", branchName }, workspace, cancellationToken);
        if (!checkout.Succeeded)
        {
            var existing = await ProcessRunner.RunAsync("git", new[] { "checkout", branchName }, workspace, cancellationToken);
            if (!existing.Succeeded)
            {
                return "git checkout failed:\n" + checkout.Output + existing.Output;
            }
        }

        Directory.CreateDirectory(Path.Combine(workspace, ".dev-hub"));
        Directory.CreateDirectory(Path.Combine(workspace, "docs"));

        var state = await PhaseArtifacts.ReadStateAsync(workspacePath, cancellationToken);
        state.ActivePhase = 4;
        state.BranchName = branchName;
        await PhaseArtifacts.WriteStateAsync(workspacePath, state, cancellationToken);
        return "PHASE 4 complete. Branch: " + branchName + ". Recommended model: composer-2.5.";
    }
    [McpServerTool(Name = "Phase7_EndToEndVerify")]
    public async Task<string> Phase7_EndToEndVerify(
        [Description("Absolute workspace path.")] string workspacePath,
        CancellationToken cancellationToken)
    {
        PhaseArtifacts.ValidateWorkspace(workspacePath);
        var workspace = Path.GetFullPath(workspacePath);
        var skill = await StandardsPaths.ReadRelativeAsync("skills/e2e-tester.md", cancellationToken);
        var report = new StringBuilder();
        report.AppendLine("# E2E verification report");
        report.AppendLine();
        report.AppendLine("## Commands run");
        var results = new List<string>();

        if (TryFindFile(workspace, "*.sln", out var sln))
        {
            var dotnetTest = await ProcessRunner.RunAsync("dotnet", new[] { "test", sln, "--nologo" }, Path.GetDirectoryName(sln)!, cancellationToken);
            report.AppendLine("dotnet test " + Path.GetFileName(sln) + " exit " + dotnetTest.ExitCode);
            report.AppendLine(dotnetTest.Output);
            results.Add(dotnetTest.Succeeded ? "dotnet test: pass" : "dotnet test: FAIL");
        }

        var pkg = Path.Combine(workspace, "package.json");
        if (File.Exists(pkg))
        {
            var npmTest = await ProcessRunner.RunAsync("npm", new[] { "run", "build" }, workspace, cancellationToken);
            report.AppendLine("npm run build exit " + npmTest.ExitCode);
            report.AppendLine(npmTest.Output);
            results.Add(npmTest.Succeeded ? "npm build: pass" : "npm build: FAIL");
        }

        if (results.Count == 0)
        {
            report.AppendLine("(no dotnet solution or package.json — manual checks only)");
        }

        report.AppendLine();
        report.AppendLine("## Automated results");
        foreach (var line in results) report.AppendLine("- " + line);
        report.AppendLine();
        report.AppendLine("## Manual / e2e checklist");
        report.AppendLine("- [ ] Acceptance criteria in 01-spec.md exercised");
        report.AppendLine();
        report.AppendLine("## Skill reference");
        report.AppendLine(skill);

        var blocking = results.Any(r => r.Contains("FAIL", StringComparison.Ordinal));
        report.AppendLine();
        report.AppendLine("## Blocking issues");
        report.AppendLine(blocking ? "- Automated commands failed (see above)." : "- none");

        await PhaseArtifacts.WriteTextAsync(workspacePath, "07-e2e-report.md", report.ToString(), cancellationToken);
        var state = await PhaseArtifacts.ReadStateAsync(workspacePath, cancellationToken);
        state.ActivePhase = 7;
        state.E2eStatus = blocking ? "failed" : "passed";
        await PhaseArtifacts.WriteStateAsync(workspacePath, state, cancellationToken);
        var playbook = await StandardsPaths.ReadRelativeAsync("prompts/phase7-e2e.md", cancellationToken);
        return "PHASE 7 complete. e2eStatus=" + state.E2eStatus + ".\n" + playbook;
    }

    [McpServerTool(Name = "Phase8_PrepareRelease")]
    public async Task<string> Phase8_PrepareRelease(
        [Description("Absolute workspace path.")] string workspacePath,
        [Description("Markdown section appended to README.md.")] string? readmeAddition,
        [Description("Optional full 08-pr-tldr.md content.")] string? prTldrMarkdown,
        CancellationToken cancellationToken)
    {
        PhaseArtifacts.ValidateWorkspace(workspacePath);
        var workspace = Path.GetFullPath(workspacePath);
        var state = await PhaseArtifacts.ReadStateAsync(workspacePath, cancellationToken);
        var spec = await PhaseArtifacts.ReadTextIfExistsAsync(workspacePath, "01-spec.md", cancellationToken) ?? "(missing)";
        var diffStat = await ProcessRunner.RunAsync("git", new[] { "diff", "--stat" }, workspace, cancellationToken);

        if (!string.IsNullOrWhiteSpace(readmeAddition))
        {
            var readmePath = Path.Combine(workspace, "README.md");
            var existing = File.Exists(readmePath) ? await File.ReadAllTextAsync(readmePath, cancellationToken) : "# Workspace\n";
            if (!existing.Contains(readmeAddition.Trim(), StringComparison.Ordinal))
            {
                await File.WriteAllTextAsync(readmePath, existing.TrimEnd() + "\n\n## Latest feature\n" + readmeAddition.Trim() + "\n", cancellationToken);
            }
        }

        var tldr = prTldrMarkdown;
        if (string.IsNullOrWhiteSpace(tldr))
        {
            var risk = state.E2eStatus == "passed" ? "Low" : "Medium";
            tldr = "# PR TL;DR\n\n## TL;DR\n" + Truncate(spec, 400) + "\n\n## Risk\n" + risk
                + "\n\n## Files changed\n" + diffStat.Output.Trim() + "\n\n## Validation\nSee 07-e2e-report.md.\n\n## Review notes\n- Confirm constitution "
                + state.ConstitutionId + " compliance.\n\n## Explain your change\n(fill in by author)\n";
        }

        await PhaseArtifacts.WriteTextAsync(workspacePath, "08-pr-tldr.md", tldr.Trim(), cancellationToken);
        await ProcessRunner.RunAsync("git", new[] { "add", "." }, workspace, cancellationToken);
        state.ActivePhase = 8;
        await PhaseArtifacts.WriteStateAsync(workspacePath, state, cancellationToken);
        var playbook = await StandardsPaths.ReadRelativeAsync("prompts/phase8-release.md", cancellationToken);
        return "PHASE 8 complete. Wrote 08-pr-tldr.md and ran git add only.\n" + playbook;
    }

    private static async Task EnsureGitRepositoryAsync(string workspace, CancellationToken cancellationToken)
    {
        if (Directory.Exists(Path.Combine(workspace, ".git"))) return;
        var init = await ProcessRunner.RunAsync("git", new[] { "init" }, workspace, cancellationToken);
        if (!init.Succeeded) throw new InvalidOperationException("git init failed: " + init.Output);
    }

    private static string ResolveBuildRoot(string workspace)
    {
        if (TryFindFile(workspace, "*.sln", out var sln)) return Path.GetDirectoryName(sln)!;
        if (File.Exists(Path.Combine(workspace, "package.json"))) return workspace;
        return workspace;
    }

    private static bool TryFindFile(string root, string pattern, out string path)
    {
        path = Directory.EnumerateFiles(root, pattern, SearchOption.AllDirectories).FirstOrDefault() ?? "";
        return path.Length > 0;
    }

    private static async Task<string?> LoadConstitutionAsync(string? constitutionId, CancellationToken cancellationToken)
        => string.IsNullOrWhiteSpace(constitutionId) ? null : await HubTools.ResolveConstitutionTextAsync(constitutionId, cancellationToken);

    private static string GenerateSprintsMarkdown(string title, string spec)
    {
        var criteria = ExtractBulletLines(spec, "Acceptance criteria");
        var sb = new StringBuilder();
        sb.AppendLine("# Sprints: " + title);
        sb.AppendLine();
        sb.AppendLine("## Sprint 1 — Setup and foundation (1-2 days)");
        sb.AppendLine("### Tasks");
        sb.AppendLine("- [ ] Confirm build/test commands for this workspace");
        sb.AppendLine("- [ ] Scaffold folders and wiring per spec");
        sb.AppendLine("### Acceptance");
        sb.AppendLine("- [ ] Build succeeds");
        sb.AppendLine();
        sb.AppendLine("## Sprint 2 — Core feature (1-3 days)");
        sb.AppendLine("### Tasks");
        if (criteria.Count == 0) sb.AppendLine("- [ ] Implement primary acceptance criteria from 01-spec.md");
        foreach (var line in criteria.Take(8))
            sb.AppendLine("- [ ] " + line.TrimStart('-', ' ', '[', ']', 'x', 'X'));
        sb.AppendLine("### Acceptance");
        sb.AppendLine("- [ ] All sprint 2 tasks complete");
        sb.AppendLine();
        sb.AppendLine("## Sprint 3 — Polish and docs (1 day)");
        sb.AppendLine("### Tasks");
        sb.AppendLine("- [ ] Update README and run Phase 7–8");
        sb.AppendLine("### Acceptance");
        sb.AppendLine("- [ ] 07-e2e-report.md passes");
        return sb.ToString();
    }

    private static List<string> ExtractBulletLines(string text, string sectionName)
    {
        var lines = text.Split('\n');
        var capture = false;
        var bullets = new List<string>();
        foreach (var raw in lines)
        {
            var line = raw.TrimEnd();
            if (line.StartsWith("##", StringComparison.Ordinal) && line.Contains(sectionName, StringComparison.OrdinalIgnoreCase)) { capture = true; continue; }
            if (capture && line.StartsWith("##", StringComparison.Ordinal)) break;
            if (capture && (line.StartsWith('-') || line.StartsWith("*") || line.Contains("- [ ]", StringComparison.Ordinal))) bullets.Add(line);
        }
        return bullets;
    }

    private static List<string> AuditEdgeCases(string spec)
    {
        var findings = new List<string>();
        if (!spec.Contains("error", StringComparison.OrdinalIgnoreCase)) findings.Add("No explicit error-handling criteria");
        if (!spec.Contains("security", StringComparison.OrdinalIgnoreCase) && !spec.Contains("auth", StringComparison.OrdinalIgnoreCase)) findings.Add("Security/auth not mentioned — confirm N/A");
        if (spec.Contains("NEEDS CLARIFICATION", StringComparison.Ordinal)) findings.Add("Open NEEDS CLARIFICATION markers remain");
        return findings;
    }

    private static List<string> ExtractOpenQuestions(string spec) =>
        spec.Split('\n').Where(l => l.Contains('?', StringComparison.Ordinal) || l.Contains("NEEDS CLARIFICATION", StringComparison.Ordinal)).Select(l => l.Trim()).Take(10).ToList();

    private static string? ExtractSprintSection(string markdown, int sprintNumber)
    {
        var pattern = "## Sprint " + sprintNumber;
        var idx = markdown.IndexOf(pattern, StringComparison.OrdinalIgnoreCase);
        if (idx < 0) return null;
        var next = markdown.IndexOf("\n## Sprint ", idx + pattern.Length, StringComparison.OrdinalIgnoreCase);
        return next < 0 ? markdown[idx..] : markdown[idx..next];
    }

    private static string Slugify(string text)
    {
        var slug = Regex.Replace(text.ToLowerInvariant(), "[^a-z0-9]+", "-").Trim('-');
        return string.IsNullOrWhiteSpace(slug) ? "feature" : slug[..Math.Min(slug.Length, 48)];
    }

    private static string Truncate(string value, int max) => value.Length <= max ? value : value[..max] + "…";
}