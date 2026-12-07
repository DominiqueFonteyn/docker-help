import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, convertToParamMap, provideRouter } from '@angular/router';
import { routes } from '../../app.routes';
import { SavedDockerScript } from '../../docker-scripts.service';
import { ValidateDockerfileResponse } from '../../dockerfile-validation.service';
import { EditScriptPage } from './edit-script-page';

describe('EditScriptPage', () => {
  let httpMock: HttpTestingController;

  async function setup(routeId: string | null = '7') {
    await TestBed.configureTestingModule({
      imports: [EditScriptPage],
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
    const fixture = TestBed.createComponent(EditScriptPage);
    fixture.detectChanges();
    return fixture;
  }

  afterEach(() => {
    httpMock?.verify();
  });

  it('should load the existing script and populate the edit form', async () => {
    const fixture = await setup('7');

    const req = httpMock.expectOne('/api/dockerfiles/7');
    expect(req.request.method).toBe('GET');

    const existing: SavedDockerScript = {
      id: 7,
      name: 'Node API',
      script: 'FROM node:22-alpine\nWORKDIR /app',
      createdAtUtc: '2026-12-01T15:00:00Z',
    };
    req.flush(existing);
    fixture.detectChanges();
    await fixture.whenStable();

    const compiled = fixture.nativeElement as HTMLElement;
    const nameInput = compiled.querySelector(
      'input[data-testid="edit-script-name-input"]'
    ) as HTMLInputElement;
    const scriptInput = compiled.querySelector(
      'textarea[data-testid="edit-dockerfile-input"]'
    ) as HTMLTextAreaElement;

    expect(nameInput.value).toBe('Node API');
    expect(scriptInput.value).toBe('FROM node:22-alpine\nWORKDIR /app');
    expect(
      compiled.querySelector('a[data-testid="delete-script-link"]')?.getAttribute('href')
    ).toBe('/scripts/7/delete');
  });

  it('should show an error when the script ID is invalid', async () => {
    const fixture = await setup('abc');
    await fixture.whenStable();

    const compiled = fixture.nativeElement as HTMLElement;
    expect(compiled.querySelector('[data-testid="edit-load-error"]')?.textContent).toContain(
      'Invalid Docker script ID.'
    );
  });

  it('should show a not-found error when the script does not exist', async () => {
    const fixture = await setup('999');

    const req = httpMock.expectOne('/api/dockerfiles/999');
    req.flush('Not Found', { status: 404, statusText: 'Not Found' });
    fixture.detectChanges();
    await fixture.whenStable();

    const compiled = fixture.nativeElement as HTMLElement;
    expect(compiled.querySelector('[data-testid="edit-load-error"]')?.textContent).toContain(
      'could not be found'
    );
  });

  it('should show an error when trying to save with an empty name', async () => {
    const fixture = await setup('7');

    httpMock.expectOne('/api/dockerfiles/7').flush({
      id: 7,
      name: 'Node API',
      script: 'FROM node:22-alpine',
      createdAtUtc: '2026-12-01T15:00:00Z',
    });
    fixture.detectChanges();
    await fixture.whenStable();

    const compiled = fixture.nativeElement as HTMLElement;
    const nameInput = compiled.querySelector(
      'input[data-testid="edit-script-name-input"]'
    ) as HTMLInputElement;
    nameInput.value = '   ';
    nameInput.dispatchEvent(new Event('input'));

    const saveBtn = compiled.querySelector(
      'button[data-testid="save-changes-btn"]'
    ) as HTMLButtonElement;
    saveBtn.click();
    fixture.detectChanges();
    await fixture.whenStable();

    expect(compiled.querySelector('[data-testid="edit-save-error"]')?.textContent).toContain(
      'Please enter a name'
    );
  });

  it('should send updated script to PUT API and show confirmation', async () => {
    const fixture = await setup('7');

    httpMock.expectOne('/api/dockerfiles/7').flush({
      id: 7,
      name: 'Node API',
      script: 'FROM node:22-alpine',
      createdAtUtc: '2026-12-01T15:00:00Z',
    });
    fixture.detectChanges();
    await fixture.whenStable();

    const compiled = fixture.nativeElement as HTMLElement;
    const nameInput = compiled.querySelector(
      'input[data-testid="edit-script-name-input"]'
    ) as HTMLInputElement;
    nameInput.value = 'Node 22 API';
    nameInput.dispatchEvent(new Event('input'));

    const scriptInput = compiled.querySelector(
      'textarea[data-testid="edit-dockerfile-input"]'
    ) as HTMLTextAreaElement;
    scriptInput.value = 'FROM node:22-alpine\nEXPOSE 3000';
    scriptInput.dispatchEvent(new Event('input'));

    const saveBtn = compiled.querySelector(
      'button[data-testid="save-changes-btn"]'
    ) as HTMLButtonElement;
    saveBtn.click();

    const putReq = httpMock.expectOne('/api/dockerfiles/7');
    expect(putReq.request.method).toBe('PUT');
    expect(putReq.request.body).toEqual({
      name: 'Node 22 API',
      script: 'FROM node:22-alpine\nEXPOSE 3000',
    });

    putReq.flush({
      id: 7,
      name: 'Node 22 API',
      script: 'FROM node:22-alpine\nEXPOSE 3000',
      createdAtUtc: '2026-12-01T15:00:00Z',
    });
    fixture.detectChanges();
    await fixture.whenStable();

    expect(compiled.querySelector('[data-testid="edit-save-success"]')?.textContent).toContain(
      'Updated "Node 22 API".'
    );
  });

  it('should validate the edited script against the validation API', async () => {
    const fixture = await setup('7');

    httpMock.expectOne('/api/dockerfiles/7').flush({
      id: 7,
      name: 'Node API',
      script: 'FROM node:22-alpine',
      createdAtUtc: '2026-12-01T15:00:00Z',
    });
    fixture.detectChanges();
    await fixture.whenStable();

    const compiled = fixture.nativeElement as HTMLElement;
    const validateBtn = compiled.querySelector(
      'button[data-testid="validate-btn"]'
    ) as HTMLButtonElement;
    validateBtn.click();

    const valReq = httpMock.expectOne('/api/dockerfiles/validate');
    expect(valReq.request.method).toBe('POST');

    const mockResponse: ValidateDockerfileResponse = {
      isValid: true,
      summary: 'Dockerfile is valid with no issues.',
      instructionCount: 1,
      stages: [{ line: 1, baseImage: 'node:22-alpine', alias: null }],
      issues: [],
    };
    valReq.flush(mockResponse);
    fixture.detectChanges();
    await fixture.whenStable();

    expect(compiled.textContent).toContain('Dockerfile is valid with no issues.');
  });
});
