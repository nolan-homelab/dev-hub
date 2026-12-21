import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { HubConnection, HubConnectionBuilder, LogLevel } from '@microsoft/signalr';
import { AgentEvent, RunTaskRequest, WorkspaceDiff, WorkspaceInfo } from './models';

const API_BASE = 'http://localhost:5118';

@Injectable({ providedIn: 'root' })
export class HubApi {
  private readonly http = inject(HttpClient);
  private connection: HubConnection | null = null;

  listWorkspaces() {
    return this.http.get<WorkspaceInfo[]>(`${API_BASE}/api/workspaces`);
  }

  getDiff(workspacePath: string) {
    return this.http.get<WorkspaceDiff>(`${API_BASE}/api/workspaces/diff`, {
      params: { workspacePath },
    });
  }

  runTask(request: RunTaskRequest) {
    return this.http.post(`${API_BASE}/api/tasks/run`, request);
  }

  async connect(onEvent: (event: AgentEvent) => void): Promise<void> {
    if (this.connection) {
      return;
    }

    this.connection = new HubConnectionBuilder()
      .withUrl(`${API_BASE}/hubs/agent`)
      .withAutomaticReconnect()
      .configureLogging(LogLevel.Warning)
      .build();

    this.connection.on('agentEvent', onEvent);
    await this.connection.start();
  }
}
