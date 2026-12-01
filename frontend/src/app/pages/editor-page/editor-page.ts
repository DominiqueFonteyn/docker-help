import { HttpErrorResponse } from '@angular/common/http';
import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { DockerScriptsService, SavedDockerScript } from '../../docker-scripts.service';
import {
  DockerfileValidationService,
  ValidateDockerfileResponse,
  ValidationSeverity,
} from '../../dockerfile-validation.service';

const SAMPLE_VALID = `FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY . .
RUN dotnet publish -c Release -o /app/publish

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /app/publish .
EXPOSE 8080/tcp
ENTRYPOINT ["dotnet", "DockerHelper.Api.dll"]`;

const SAMPLE_WARNINGS = `from ubuntu:latest
MAINTAINER dev@example.com
WORKDIR app
ADD app.tar /app/
ADD README.md /app/README.md
RUN apt-get update && apt-get install curl
CMD ["echo", "first"]
CMD ["echo", "second"]`;

const SAMPLE_ERRORS = `RUN echo "Missing FROM before RUN"
FROM alpine:3.20
FOOBAR invalid-instruction
COPY only-source
EXPOSE 99999
CMD ['echo', 'single quotes are invalid JSON']`;

@Component({
  imports: [RouterLink],
  selector: 'app-editor-page',
  templateUrl: './editor-page.html',
})
export class EditorPage implements OnInit {
  private readonly validationService = inject(DockerfileValidationService);
  private readonly scriptsService = inject(DockerScriptsService);
  private readonly route = inject(ActivatedRoute);

  protected readonly scriptName = signal('');
  protected readonly script = signal(SAMPLE_VALID);
  protected readonly isLoading = signal(false);
  protected readonly isSaving = signal(false);
  protected readonly result = signal<ValidateDockerfileResponse | null>(null);
  protected readonly errorMessage = signal<string | null>(null);
  protected readonly saveErrorMessage = signal<string | null>(null);
  protected readonly savedScript = signal<SavedDockerScript | null>(null);

  protected readonly lineCount = computed(() => {
    const content = this.script();
    return content.length === 0 ? 1 : content.split(/\r?\n/).length;
  });

  protected readonly errorCount = computed(
    () => this.result()?.issues.filter((i) => i.severity === 'Error').length ?? 0
  );

  protected readonly warningCount = computed(
    () => this.result()?.issues.filter((i) => i.severity === 'Warning').length ?? 0
  );

  protected readonly infoCount = computed(
    () => this.result()?.issues.filter((i) => i.severity === 'Info').length ?? 0
  );

  ngOnInit(): void {
    const scriptIdParam = this.route.snapshot.queryParamMap.get('scriptId');
    if (scriptIdParam) {
      const id = Number(scriptIdParam);
      if (Number.isInteger(id) && id > 0) {
        this.loadSavedScript(id);
      }
    }
  }

  private loadSavedScript(id: number): void {
    this.scriptsService.getScriptById(id).subscribe({
      next: (saved) => {
        this.scriptName.set(saved.name);
        this.script.set(saved.script);
        this.result.set(null);
        this.errorMessage.set(null);
        this.saveErrorMessage.set(null);
        this.savedScript.set(null);
      },
      error: () => {
        this.saveErrorMessage.set('Could not load the selected Docker script.');
      },
    });
  }

  protected onScriptNameInput(event: Event): void {
    const target = event.target as HTMLInputElement;
    this.scriptName.set(target.value);
    this.saveErrorMessage.set(null);
    this.savedScript.set(null);
  }

  protected onScriptInput(event: Event): void {
    const target = event.target as HTMLTextAreaElement;
    this.script.set(target.value);
    this.savedScript.set(null);
  }

  protected onEditorKeydown(event: KeyboardEvent): void {
    if ((event.ctrlKey || event.metaKey) && event.key === 'Enter') {
      event.preventDefault();
      this.validate();
    }
  }

  protected loadSample(type: 'valid' | 'warnings' | 'errors'): void {
    const sampleMap = {
      valid: SAMPLE_VALID,
      warnings: SAMPLE_WARNINGS,
      errors: SAMPLE_ERRORS,
    };
    this.script.set(sampleMap[type]);
    this.result.set(null);
    this.errorMessage.set(null);
    this.saveErrorMessage.set(null);
    this.savedScript.set(null);
  }

  protected clear(): void {
    this.scriptName.set('');
    this.script.set('');
    this.result.set(null);
    this.errorMessage.set(null);
    this.saveErrorMessage.set(null);
    this.savedScript.set(null);
  }

  protected validate(): void {
    if (this.isLoading()) {
      return;
    }

    this.isLoading.set(true);
    this.errorMessage.set(null);

    this.validationService.validate(this.script()).subscribe({
      next: (response) => {
        this.result.set(response);
        this.isLoading.set(false);
      },
      error: () => {
        this.errorMessage.set(
          'Could not reach the validation API. Make sure the ASP.NET Core backend is running.'
        );
        this.result.set(null);
        this.isLoading.set(false);
      },
    });
  }

  protected save(): void {
    if (this.isSaving()) {
      return;
    }

    const name = this.scriptName().trim();
    const content = this.script();

    if (!name) {
      this.saveErrorMessage.set('Please enter a name for this Docker script before saving.');
      this.savedScript.set(null);
      return;
    }

    if (!content.trim()) {
      this.saveErrorMessage.set('Please enter a Dockerfile script before saving.');
      this.savedScript.set(null);
      return;
    }

    this.isSaving.set(true);
    this.saveErrorMessage.set(null);
    this.savedScript.set(null);

    this.scriptsService.saveScript(name, content).subscribe({
      next: (saved) => {
        this.savedScript.set(saved);
        this.scriptName.set(saved.name);
        this.isSaving.set(false);
      },
      error: (err: HttpErrorResponse) => {
        const apiError = typeof err.error?.error === 'string' ? err.error.error : null;
        this.saveErrorMessage.set(
          apiError ??
            'Could not save the Docker script. Make sure the backend and database are running.'
        );
        this.isSaving.set(false);
      },
    });
  }

  protected severityBadgeClass(severity: ValidationSeverity): string {
    switch (severity) {
      case 'Error':
        return 'bg-rose-500/15 text-rose-300 ring-1 ring-inset ring-rose-500/30';
      case 'Warning':
        return 'bg-amber-500/15 text-amber-300 ring-1 ring-inset ring-amber-500/30';
      case 'Info':
        return 'bg-sky-500/15 text-sky-300 ring-1 ring-inset ring-sky-500/30';
    }
  }
}
