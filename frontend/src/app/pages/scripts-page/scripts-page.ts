import { DatePipe } from '@angular/common';
import { Component, OnInit, inject, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { DockerScriptsService, SavedDockerScript } from '../../docker-scripts.service';

@Component({
  imports: [DatePipe, RouterLink],
  selector: 'app-scripts-page',
  templateUrl: './scripts-page.html',
})
export class ScriptsPage implements OnInit {
  private readonly scriptsService = inject(DockerScriptsService);
  private readonly router = inject(Router);

  protected readonly scripts = signal<SavedDockerScript[]>([]);
  protected readonly isLoading = signal(true);
  protected readonly errorMessage = signal<string | null>(null);
  protected readonly deletedScriptName = signal<string | null>(null);

  constructor() {
    const navState = this.router.currentNavigation()?.extras.state as
      | { deletedScriptName?: unknown }
      | undefined;
    const stateName =
      typeof navState?.deletedScriptName === 'string'
        ? navState.deletedScriptName
        : typeof history.state?.deletedScriptName === 'string'
          ? history.state.deletedScriptName
          : null;
    if (stateName) {
      this.deletedScriptName.set(stateName);
    }
  }

  ngOnInit(): void {
    this.loadScripts();
  }

  protected dismissDeletedBanner(): void {
    this.deletedScriptName.set(null);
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
