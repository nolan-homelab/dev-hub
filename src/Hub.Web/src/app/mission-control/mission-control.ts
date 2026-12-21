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
  readonly tools = signal<McpToolChip[]>([
    { name: 'GetStandards', enabled: true },
    { name: 'VerifyBuild', enabled: true },
  ]);

  readonly pipelines: PipelineCard[] = [
    {
      name: 'Scaffold Feature',
      description: 'Generate a feature that follows STACK.md.',
      prompt: 'Scaffold the requested feature in this workspace using the Dev Hub standards.',
    },
    {
      name: 'UI Polish',
      description: 'Tighten layout, spacing, and Mission Control styling.',
      prompt: 'Polish the UI in this workspace using the Mission Control Tailwind tokens.',
    },
    {
      name: 'Standards Audit',
      description: 'Review the workspace against STACK.md.',
      prompt: 'Audit this workspace against STACK.md and report every violation.',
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
  }

  applyPipeline(pipeline: PipelineCard): void {
    this.pipelineName.set(pipeline.name);
    this.prompt.set(pipeline.prompt);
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

  private appendLog(event: AgentEvent): void {
    this.logs.update((logs) => [...logs, event]);
  }
}
