export interface WorkspaceInfo {
  name: string;
  path: string;
}

export interface AgentEvent {
  kind: string;
  message: string;
  timestamp: string;
  toolName?: string | null;
}

export interface WorkspaceDiff {
  workspacePath: string;
  diff: string;
  hasChanges: boolean;
}

export interface RunTaskRequest {
  workspacePath: string;
  pipelineName: string;
  prompt: string;
  enabledTools?: string[];
}

export interface PipelineCard {
  name: string;
  description: string;
  prompt: string;
}

export interface McpToolChip {
  name: string;
  enabled: boolean;
}
