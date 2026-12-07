import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, Router, convertToParamMap, provideRouter } from '@angular/router';
import { vi } from 'vitest';
import { routes } from '../../app.routes';
import { SavedDockerScript } from '../../docker-scripts.service';
import { DeleteScriptPage } from './delete-script-page';

describe('DeleteScriptPage', () => {
  let httpMock: HttpTestingController;
  let router: Router;

  async function setup(routeId: string | null = '5') {
    await TestBed.configureTestingModule({
      imports: [DeleteScriptPage],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter(routes),
        {
          provide: ActivatedRoute,
          useValue: {
            snapshot: {
              paramMap: convertToParamMap(routeId === null ? {} : { id: routeId }),
            },
          },
        },
      ],
    }).compileComponents();

    httpMock = TestBed.inject(HttpTestingController);
    router = TestBed.inject(Router);
    const fixture = TestBed.createComponent(DeleteScriptPage);
    fixture.detectChanges();
    return fixture;
  }

  afterEach(() => {
    httpMock?.verify();
  });

  it('should load the script and display deletion confirmation with preview', async () => {
    const fixture = await setup('5');

    const req = httpMock.expectOne('/api/dockerfiles/5');
    expect(req.request.method).toBe('GET');

    const existing: SavedDockerScript = {
      id: 5,
      name: 'Legacy Script',
      script: 'FROM alpine:3.19\nCMD ["sh"]',
      createdAtUtc: '2026-12-01T12:00:00Z',
    };
    req.flush(existing);
    fixture.detectChanges();
    await fixture.whenStable();

    const compiled = fixture.nativeElement as HTMLElement;
    expect(compiled.textContent).toContain('Confirm permanent deletion');
    expect(compiled.textContent).toContain('Legacy Script');
    expect(compiled.querySelector('[data-testid="delete-script-preview"]')?.textContent).toContain(
      'FROM alpine:3.19'
    );
  });

  it('should show an error when the script ID is invalid', async () => {
    const fixture = await setup('not-a-number');
    await fixture.whenStable();

    const compiled = fixture.nativeElement as HTMLElement;
    expect(compiled.querySelector('[data-testid="delete-load-error"]')?.textContent).toContain(
      'Invalid Docker script ID.'
    );
  });

  it('should show a not-found error when the script does not exist', async () => {
    const fixture = await setup('404');

    const req = httpMock.expectOne('/api/dockerfiles/404');
    req.flush('Not Found', { status: 404, statusText: 'Not Found' });
    fixture.detectChanges();
    await fixture.whenStable();

    const compiled = fixture.nativeElement as HTMLElement;
    expect(compiled.querySelector('[data-testid="delete-load-error"]')?.textContent).toContain(
      'could not be found'
    );
  });

  it('should delete the script and navigate back to saved scripts on confirm', async () => {
    const fixture = await setup('5');
    const navigateSpy = vi.spyOn(router, 'navigate').mockResolvedValue(true);

    httpMock.expectOne('/api/dockerfiles/5').flush({
      id: 5,
      name: 'Legacy Script',
      script: 'FROM alpine:3.19',
      createdAtUtc: '2026-12-01T12:00:00Z',
    });
    fixture.detectChanges();
    await fixture.whenStable();

    const compiled = fixture.nativeElement as HTMLElement;
    const deleteBtn = compiled.querySelector(
      'button[data-testid="confirm-delete-btn"]'
    ) as HTMLButtonElement;
    deleteBtn.click();

    const deleteReq = httpMock.expectOne('/api/dockerfiles/5');
    expect(deleteReq.request.method).toBe('DELETE');
    deleteReq.flush(null, { status: 204, statusText: 'No Content' });
    fixture.detectChanges();
    await fixture.whenStable();

    expect(navigateSpy).toHaveBeenCalledWith(['/scripts'], {
      state: { deletedScriptName: 'Legacy Script' },
    });
  });

  it('should display an error message if deletion fails', async () => {
    const fixture = await setup('5');

    httpMock.expectOne('/api/dockerfiles/5').flush({
      id: 5,
      name: 'Legacy Script',
      script: 'FROM alpine:3.19',
      createdAtUtc: '2026-12-01T12:00:00Z',
    });
    fixture.detectChanges();
    await fixture.whenStable();

    const compiled = fixture.nativeElement as HTMLElement;
    const deleteBtn = compiled.querySelector(
      'button[data-testid="confirm-delete-btn"]'
    ) as HTMLButtonElement;
    deleteBtn.click();

    const deleteReq = httpMock.expectOne('/api/dockerfiles/5');
    deleteReq.flush('Server Error', { status: 500, statusText: 'Internal Server Error' });
    fixture.detectChanges();
    await fixture.whenStable();

    expect(compiled.querySelector('[data-testid="delete-error"]')?.textContent).toContain(
      'Could not delete the Docker script'
    );
  });
});
