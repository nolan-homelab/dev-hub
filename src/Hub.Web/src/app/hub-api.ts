import { HttpClient, HttpResponse } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { map, Observable } from 'rxjs';
import { HubConnection, HubConnectionBuilder, LogLevel } from '@microsoft/signalr';
import { environment } from '../environments/environment';
import { AgentEvent, PhaseRoutingInfo, RunTaskRequest, WorkspaceDiff, WorkspaceInfo } from './models';

const API_BASE = environment.apiBaseUrl;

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

  getPhaseRouting(workspacePath: string): Observable<PhaseRoutingInfo | null> {
    return this.http
      .get<PhaseRoutingInfo>(`${API_BASE}/api/workspaces/phase-routing`, {
        params: { workspacePath },
        observe: 'response',
      })
      .pipe(
        map((response: HttpResponse<PhaseRoutingInfo>) =>
          response.status === 204 ? null : response.body,
        ),
      );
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