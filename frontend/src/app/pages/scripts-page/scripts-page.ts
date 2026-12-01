import { DatePipe } from '@angular/common';
import { Component, OnInit, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { DockerScriptsService, SavedDockerScript } from '../../docker-scripts.service';

@Component({
  imports: [DatePipe, RouterLink],
  selector: 'app-scripts-page',
  templateUrl: './scripts-page.html',
})
export class ScriptsPage implements OnInit {
  private readonly scriptsService = inject(DockerScriptsService);

  protected readonly scripts = signal<SavedDockerScript[]>([]);
  protected readonly isLoading = signal(true);
  protected readonly errorMessage = signal<string | null>(null);

  ngOnInit(): void {
    this.loadScripts();
  }

  protected loadScripts(): void {
    this.isLoading.set(true);
    this.errorMessage.set(null);

    this.scriptsService.getScripts().subscribe({
      next: (scripts) => {
        this.scripts.set(scripts);
        this.isLoading.set(false);
      },
      error: () => {
        this.errorMessage.set(
          'Could not load saved Docker scripts. Make sure the backend and database are running.'
        );
        this.isLoading.set(false);
      },
    });
  }

  protected lineCount(script: string): number {
    return script.length === 0 ? 1 : script.split(/\r?\n/).length;
  }
}
