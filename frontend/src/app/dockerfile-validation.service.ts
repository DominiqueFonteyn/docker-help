import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';

export type ValidationSeverity = 'Error' | 'Warning' | 'Info';

export interface ValidationIssue {
  line: number;
  severity: ValidationSeverity;
  code: string;
  message: string;
  suggestion?: string | null;
}

export interface DockerfileStage {
  line: number;
  baseImage: string;
  alias?: string | null;
}

export interface ValidateDockerfileResponse {
  isValid: boolean;
  summary: string;
  instructionCount: number;
  stages: DockerfileStage[];
  issues: ValidationIssue[];
}

@Injectable({
  providedIn: 'root',
})
export class DockerfileValidationService {
  private readonly http = inject(HttpClient);

  validate(script: string): Observable<ValidateDockerfileResponse> {
    return this.http.post<ValidateDockerfileResponse>('/api/dockerfiles/validate', { script });
  }
}
