import { DatePipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { DockerScriptsService, SavedDockerScript } from '../../docker-scripts.service';
import {
  DockerfileValidationService,
  ValidateDockerfileResponse,
  ValidationSeverity,
} from '../../dockerfile-validation.service';

@Component({
  imports: [DatePipe, RouterLink],
  selector: 'app-edit-script-page',
  templateUrl: './edit-script-page.html',
})
export class EditScriptPage implements OnInit {
  private readonly route = inject(ActivatedRoute);
  private readonly scriptsService = inject(DockerScriptsService);
  private readonly validationService = inject(DockerfileValidationService);

  protected readonly isLoadingScript = signal(true);
  protected readonly loadErrorMessage = signal<string | null>(null);
  protected readonly loadedScript = signal<SavedDockerScript | null>(null);

  protected readonly scriptName = signal('');
  protected readonly script = signal('');
  protected readonly isValidating = signal(false);
  protected readonly isSaving = signal(false);
  protected readonly result = signal<ValidateDockerfileResponse | null>(null);
  protected readonly validationErrorMessage = signal<string | null>(null);
  protected readonly saveErrorMessage = signal<string | null>(null);
  protected readonly updatedScript = signal<SavedDockerScript | null>(null);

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
    const idParam = this.route.snapshot.paramMap.get('id');
    const id = Number(idParam);

    if (!idParam || !Number.isInteger(id) || id <= 0) {
      this.loadErrorMessage.set('Invalid Docker script ID.');
      this.isLoadingScript.set(false);
      return;
    }

    this.loadScript(id);
  }

  private loadScript(id: number): void {
    this.isLoadingScript.set(true);
    this.loadErrorMessage.set(null);

    this.scriptsService.getScriptById(id).subscribe({
      next: (saved) => {
        this.loadedScript.set(saved);
        this.scriptName.set(saved.name);
        this.script.set(saved.script);
        this.isLoadingScript.set(false);
      },
      error: (err: HttpErrorResponse) => {
        if (err.status === 404) {
          this.loadErrorMessage.set('The requested Docker script could not be found.');
        } else {
          this.loadErrorMessage.set(
            'Could not load the Docker script. Make sure the backend and database are running.'
          );
        }
        this.isLoadingScript.set(false);
      },
    });
  }

  protected onScriptNameInput(event: Event): void {
    const target = event.target as HTMLInputElement;
    this.scriptName.set(target.value);
    this.saveErrorMessage.set(null);
    this.updatedScript.set(null);
  }

  protected onScriptInput(event: Event): void {
    const target = event.target as HTMLTextAreaElement;
    this.script.set(target.value);
    this.saveErrorMessage.set(null);
    this.updatedScript.set(null);
  }

  protected onEditorKeydown(event: KeyboardEvent): void {
    if ((event.ctrlKey || event.metaKey) && event.key === 'Enter') {
      event.preventDefault();
      this.validate();
    }
  }

  protected validate(): void {
    if (this.isValidating()) {
      return;
    }

    this.isValidating.set(true);
    this.validationErrorMessage.set(null);

    this.validationService.validate(this.script()).subscribe({
      next: (response) => {
        this.result.set(response);
        this.isValidating.set(false);
      },
      error: () => {
        this.validationErrorMessage.set(
          'Could not reach the validation API. Make sure the ASP.NET Core backend is running.'
        );
        this.result.set(null);
        this.isValidating.set(false);
      },
    });
  }

  protected saveChanges(): void {
    const existing = this.loadedScript();
    if (!existing || this.isSaving()) {
      return;
    }

    const name = this.scriptName().trim();
    const content = this.script();

    if (!name) {
      this.saveErrorMessage.set('Please enter a name for this Docker script before saving.');
      this.updatedScript.set(null);
      return;
    }

    if (!content.trim()) {
      this.saveErrorMessage.set('Please enter a Dockerfile script before saving.');
      this.updatedScript.set(null);
      return;
    }

    this.isSaving.set(true);
    this.saveErrorMessage.set(null);
    this.updatedScript.set(null);

    this.scriptsService.updateScript(existing.id, name, content).subscribe({
      next: (updated) => {
        this.loadedScript.set(updated);
        this.updatedScript.set(updated);
        this.scriptName.set(updated.name);
        this.script.set(updated.script);
        this.isSaving.set(false);
      },
      error: (err: HttpErrorResponse) => {
        const apiError = typeof err.error?.error === 'string' ? err.error.error : null;
        if (err.status === 404) {
          this.saveErrorMessage.set(
            'This Docker script no longer exists and could not be updated.'
          );
        } else {
          this.saveErrorMessage.set(
            apiError ??
              'Could not update the Docker script. Make sure the backend and database are running.'
          );
        }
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
