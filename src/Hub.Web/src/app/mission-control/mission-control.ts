import { DatePipe } from '@angular/common';
import { Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { HubApi } from '../hub-api';
import { AgentEvent, McpToolChip, PipelineCard, WorkspaceInfo } from '../models';

@Component({
  selector: 'app-mission-control',
  imports: [FormsModule, DatePipe],
  templateUrl: './mission-control.html',
})
export class MissionControl {
  private readonly api = inject(HubApi);

  readonly workspaces = signal<WorkspaceInfo[]>([]);
  readonly selectedWorkspace = signal<WorkspaceInfo | null>(null);
  readonly prompt = signal('');
  readonly pipelineName = signal('Custom');
  readonly logs = signal<AgentEvent[]>([]);
  readonly running = signal(false);
  readonly connectionState = signal('disconnected');
  readonly buildStatus = signal('IDLE');
  readonly buildDetail = signal('No verification run yet.');
  readonly diffPreview = signal('Select a workspace to load the staged Git diff.');
  readonly phaseModelSummary = signal('Run Phase 2 to load model routing from 02-checklist.json');

  readonly tools = signal<McpToolChip[]>([
    { name: 'GetStandards', enabled: true },
    { name: 'VerifyBuild', enabled: true },
    { name: 'Phase1_StartResearch', enabled: true },
    { name: 'Phase2_OptimizeAndStage', enabled: true },
    { name: 'Phase3_PlanSprints', enabled: true },
    { name: 'Phase4_InitBranch', enabled: true },
    { name: 'Phase5_ReviewPlanAndScaffold', enabled: true },
    { name: 'Phase6_ExecuteSprint', enabled: true },
    { name: 'Phase7_EndToEndVerify', enabled: true },
    { name: 'Phase8_PrepareRelease', enabled: true },
  ]);

  readonly pipelines: PipelineCard[] = [
    {
      name: 'Phase 1: Research',
      description: 'Conversational specify; writes 01-spec.md.',
      recommendedModel: 'grok-4.7',
      prompt: 'Trivial smoke feature: add a NOTES.md with project tips. Constitution: dotnet-service.',
    },
    {
      name: 'Phase 2: Optimize & Stage',
      description: 'Edge-case audit and 02-checklist.json.',
      recommendedModel: 'grok-4.7',
      prompt: 'Run optimize and stage for the current feature.',
    },
    {
      name: 'Phase 3: Plan Sprints',
      description: 'Generate 03-sprints.md.',
      recommendedModel: 'grok-4.7',
      prompt: 'Plan sprints for the current feature.',
    },
    {
      name: 'Phase 4: Init Branch',
      description: 'Clean tree, checkout branch, scaffold.',
      recommendedModel: 'composer-2.5',
      prompt: 'branch: development/001-smoke-notes',
    },
    {
      name: 'Phase 5: Review Plan',
      description: 'Reviewer + constitution vs sprint scaffold.',
      recommendedModel: 'grok-4.7',
      prompt: 'Review plan and scaffold for the current feature.',
    },
    {
      name: 'Phase 6: Execute Sprint',
      description: 'Implement sprint; verify build when prompted.',
      recommendedModel: 'composer-2.5',
      prompt: 'sprint 2 — implement NOTES.md. verify build after edits.',
    },
    {
      name: 'Phase 7: E2E Verify',
      description: 'Tests/linters and 07-e2e-report.md.',
      recommendedModel: 'grok-4.7',
      prompt: 'Run end-to-end verification.',
    },
    {
      name: 'Phase 8: Prepare Release',
      description: 'README + 08-pr-tldr.md; git add only.',
      recommendedModel: 'composer-2.5',
      prompt: 'Document NOTES.md smoke feature for PR.',
    },
  ];

  readonly enabledToolNames = computed(() =>
    this.tools()
      .filter((tool) => tool.enabled)
      .map((tool) => tool.name),
  );

  readonly canRun = computed(
    () => !!this.selectedWorkspace() && this.prompt().trim().length > 0 && !this.running(),
  );

  constructor() {
    void this.initialize();
  }

  selectWorkspace(workspace: WorkspaceInfo): void {
    this.selectedWorkspace.set(workspace);
    this.refreshDiff(workspace.path);
    this.refreshPhaseRouting(workspace.path);
  }

  applyPipeline(pipeline: PipelineCard): void {
    this.pipelineName.set(pipeline.name);
    this.prompt.set(pipeline.prompt);
    if (pipeline.recommendedModel) {
      this.phaseModelSummary.set(`Card default model: ${pipeline.recommendedModel}`);
    }
  }

  toggleTool(name: string): void {
    this.tools.update((tools) =>
      tools.map((tool) => (tool.name === name ? { ...tool, enabled: !tool.enabled } : tool)),
    );
  }

  async runTask(): Promise<void> {
    const workspace = this.selectedWorkspace();
    if (!workspace || !this.canRun()) {
      return;
    }

    this.running.set(true);
    this.buildStatus.set('RUNNING');
    this.buildDetail.set('Agent pipeline in progress.');
    this.appendLog({
      kind: 'status',
      message: `Dispatching ${this.pipelineName()}…`,
      timestamp: new Date().toISOString(),
    });

    this.api
      .runTask({
        workspacePath: workspace.path,
        pipelineName: this.pipelineName(),
        prompt: this.prompt().trim(),
        enabledTools: this.enabledToolNames(),
      })
      .subscribe({
        next: () => {
          this.running.set(false);
          this.buildStatus.set('COMPLETE');
          this.buildDetail.set('Agent run finished. Review the log and staged diff.');
          this.refreshDiff(workspace.path);
          this.refreshPhaseRouting(workspace.path);
        },
        error: (error: { error?: { detail?: string; error?: string }; message?: string }) => {
          this.running.set(false);
          this.buildStatus.set('FAILED');
          this.buildDetail.set(error.error?.detail ?? error.error?.error ?? error.message ?? 'Task failed.');
        },
      });
  }

  approveAndCommit(): void {
    this.appendLog({
      kind: 'status',
      message: 'Approve & Commit is a placeholder in this scaffold.',
      timestamp: new Date().toISOString(),
    });
  }

  private async initialize(): Promise<void> {
    this.api.listWorkspaces().subscribe({
      next: (workspaces) => {
        this.workspaces.set(workspaces);
        if (workspaces[0]) {
          this.selectWorkspace(workspaces[0]);
        }
      },
      error: () => {
        this.appendLog({
          kind: 'status',
          message: 'Unable to load workspaces. Start Hub.Api on http://localhost:5118.',
          timestamp: new Date().toISOString(),
        });
      },
    });

    try {
      await this.api.connect((event) => this.onAgentEvent(event));
      this.connectionState.set('connected');
    } catch {
      this.connectionState.set('offline');
    }
  }

  private onAgentEvent(event: AgentEvent): void {
    this.appendLog(event);
    if (event.toolName === 'VerifyBuild' || event.message.includes('BUILD ')) {
      this.buildStatus.set(event.message.includes('BUILD SUCCEEDED') ? 'PASSED' : 'VERIFYING');
      this.buildDetail.set(event.message);
    }
  }

  private refreshDiff(workspacePath: string): void {
    this.api.getDiff(workspacePath).subscribe({
      next: (diff) => {
        this.diffPreview.set(diff.hasChanges ? diff.diff : 'No staged or unstaged Git changes.');
      },
      error: () => {
        this.diffPreview.set('Unable to load Git diff for this workspace.');
      },
    });
  }

  private refreshPhaseRouting(workspacePath: string): void {
    this.api.getPhaseRouting(workspacePath).subscribe({
      next: (routing) => {
        if (!routing?.recommendedModel) {
          this.phaseModelSummary.set('No 02-checklist.json yet (run Phase 2).');
          return;
        }

        const summary = Object.entries(routing.recommendedModel)
          .sort(([a], [b]) => Number(a) - Number(b))
          .map(([phase, model]) => `P${phase}: ${model}`)
          .join(' · ');
        this.phaseModelSummary.set(summary);
      },
      error: () => {
        this.phaseModelSummary.set('Unable to load phase routing.');
      },
    });
  }

  private appendLog(event: AgentEvent): void {
    this.logs.update((logs) => [...logs, event]);
  }
}