import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { routes } from '../../app.routes';
import { SavedDockerScript } from '../../docker-scripts.service';
import { ScriptsPage } from './scripts-page';

describe('ScriptsPage', () => {
  let httpMock: HttpTestingController;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [ScriptsPage],
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter(routes)],
    }).compileComponents();

    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    httpMock.verify();
  });

  it('should load and display saved Docker scripts', async () => {
    const fixture = TestBed.createComponent(ScriptsPage);
    fixture.detectChanges();

    const req = httpMock.expectOne('/api/dockerfiles');
    expect(req.request.method).toBe('GET');

    const mockScripts: SavedDockerScript[] = [
      {
        id: 2,
        name: 'Node Alpine',
        script: 'FROM node:22-alpine\nWORKDIR /app',
        createdAtUtc: '2026-12-01T15:30:00Z',
      },
      {
        id: 1,
        name: 'Alpine Base',
        script: 'FROM alpine:3.20',
        createdAtUtc: '2026-12-01T14:00:00Z',
      },
    ];
    req.flush(mockScripts);
    fixture.detectChanges();
    await fixture.whenStable();

    const compiled = fixture.nativeElement as HTMLElement;
    const cards = compiled.querySelectorAll('[data-testid="script-card"]');
    expect(cards.length).toBe(2);
    expect(compiled.textContent).toContain('Node Alpine');
    expect(compiled.textContent).toContain('FROM node:22-alpine');
    expect(compiled.textContent).toContain('Alpine Base');

    const editLinks = compiled.querySelectorAll('a[data-testid="edit-script-link"]');
    const deleteLinks = compiled.querySelectorAll('a[data-testid="delete-script-link"]');
    expect(editLinks.length).toBe(2);
    expect(deleteLinks.length).toBe(2);
    expect(editLinks[0].getAttribute('href')).toBe('/scripts/2/edit');
    expect(deleteLinks[0].getAttribute('href')).toBe('/scripts/2/delete');
    expect(editLinks[1].getAttribute('href')).toBe('/scripts/1/edit');
    expect(deleteLinks[1].getAttribute('href')).toBe('/scripts/1/delete');
  });

  it('should render empty state when no scripts exist', async () => {
    const fixture = TestBed.createComponent(ScriptsPage);
    fixture.detectChanges();

    const req = httpMock.expectOne('/api/dockerfiles');
    req.flush([]);
    fixture.detectChanges();
    await fixture.whenStable();

    const compiled = fixture.nativeElement as HTMLElement;
    expect(compiled.querySelector('[data-testid="scripts-empty"]')?.textContent).toContain(
      'No saved scripts yet'
    );
  });

  it('should render error message when API fails', async () => {
    const fixture = TestBed.createComponent(ScriptsPage);
    fixture.detectChanges();

    const req = httpMock.expectOne('/api/dockerfiles');
    req.flush('Server Error', { status: 500, statusText: 'Internal Server Error' });
    fixture.detectChanges();
    await fixture.whenStable();

    const compiled = fixture.nativeElement as HTMLElement;
    expect(compiled.querySelector('[data-testid="scripts-error"]')?.textContent).toContain(
      'Could not load saved Docker scripts'
    );
  });
});
