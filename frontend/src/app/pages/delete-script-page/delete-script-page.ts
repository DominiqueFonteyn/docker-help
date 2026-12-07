import { DatePipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { Component, OnInit, inject, signal } from '@angular/core';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { DockerScriptsService, SavedDockerScript } from '../../docker-scripts.service';

@Component({
  imports: [DatePipe, RouterLink],
  selector: 'app-delete-script-page',
  templateUrl: './delete-script-page.html',
})
export class DeleteScriptPage implements OnInit {
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly scriptsService = inject(DockerScriptsService);

  protected readonly isLoading = signal(true);
  protected readonly isDeleting = signal(false);
  protected readonly script = signal<SavedDockerScript | null>(null);
  protected readonly loadErrorMessage = signal<string | null>(null);
  protected readonly deleteErrorMessage = signal<string | null>(null);

  ngOnInit(): void {
    const idParam = this.route.snapshot.paramMap.get('id');
    const id = Number(idParam);

    if (!idParam || !Number.isInteger(id) || id <= 0) {
      this.loadErrorMessage.set('Invalid Docker script ID.');
      this.isLoading.set(false);
      return;
    }

    this.loadScript(id);
  }

  private loadScript(id: number): void {
    this.isLoading.set(true);
    this.loadErrorMessage.set(null);

    this.scriptsService.getScriptById(id).subscribe({
      next: (saved) => {
        this.script.set(saved);
        this.isLoading.set(false);
      },
      error: (err: HttpErrorResponse) => {
        if (err.status === 404) {
          this.loadErrorMessage.set('The requested Docker script could not be found.');
        } else {
          this.loadErrorMessage.set(
            'Could not load the Docker script. Make sure the backend and database are running.'
          );
        }
        this.isLoading.set(false);
      },
    });
  }

  protected confirmDelete(): void {
    const current = this.script();
    if (!current || this.isDeleting()) {
      return;
    }

    this.isDeleting.set(true);
    this.deleteErrorMessage.set(null);

    this.scriptsService.deleteScript(current.id).subscribe({
      next: () => {
        this.isDeleting.set(false);
        void this.router.navigate(['/scripts'], {
          state: { deletedScriptName: current.name },
        });
      },
      error: (err: HttpErrorResponse) => {
        if (err.status === 404) {
          this.deleteErrorMessage.set('This Docker script has already been deleted.');
        } else {
          this.deleteErrorMessage.set(
            'Could not delete the Docker script. Make sure the backend and database are running.'
          );
        }
        this.isDeleting.set(false);
      },
    });
  }

  protected lineCount(content: string): number {
    return content.length === 0 ? 1 : content.split(/\r?\n/).length;
  }
}
