import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';

export interface SavedDockerScript {
  id: number;
  name: string;
  script: string;
  createdAtUtc: string;
}

export interface SaveDockerScriptRequest {
  name: string;
  script: string;
}

@Injectable({
  providedIn: 'root',
})
export class DockerScriptsService {
  private readonly http = inject(HttpClient);

  getScripts(): Observable<SavedDockerScript[]> {
    return this.http.get<SavedDockerScript[]>('/api/dockerfiles');
  }

  getScriptById(id: number): Observable<SavedDockerScript> {
    return this.http.get<SavedDockerScript>(`/api/dockerfiles/${id}`);
  }

  saveScript(name: string, script: string): Observable<SavedDockerScript> {
    const payload: SaveDockerScriptRequest = { name, script };
    return this.http.post<SavedDockerScript>('/api/dockerfiles', payload);
  }
}
