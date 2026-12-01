import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { routes } from '../../app.routes';
import { SavedDockerScript } from '../../docker-scripts.service';
import { ValidateDockerfileResponse } from '../../dockerfile-validation.service';
import { EditorPage } from './editor-page';

describe('EditorPage', () => {
  let httpMock: HttpTestingController;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [EditorPage],
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter(routes)],
    }).compileComponents();

    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    httpMock.verify();
  });

  it('should render Validate and Save Script buttons', async () => {
    const fixture = TestBed.createComponent(EditorPage);
    await fixture.whenStable();
    const compiled = fixture.nativeElement as HTMLElement;
    expect(compiled.querySelector('button[data-testid="validate-btn"]')?.textContent).toContain(
      'Validate'
    );
    expect(compiled.querySelector('button[data-testid="save-btn"]')?.textContent).toContain(
      'Save Script'
    );
  });

  it('should send Dockerfile script to validation API and render results', async () => {
    const fixture = TestBed.createComponent(EditorPage);
    await fixture.whenStable();
    const compiled = fixture.nativeElement as HTMLElement;

    const validateBtn = compiled.querySelector(
      'button[data-testid="validate-btn"]'
    ) as HTMLButtonElement;
    validateBtn.click();

    const req = httpMock.expectOne('/api/dockerfiles/validate');
    expect(req.request.method).toBe('POST');

    const mockResponse: ValidateDockerfileResponse = {
      isValid: false,
      summary: 'Dockerfile is invalid: found 1 error.',
      instructionCount: 1,
      stages: [],
      issues: [
        {
          line: 1,
          severity: 'Error',
          code: 'DF003',
          message: "Unknown Dockerfile instruction 'FOO'.",
          suggestion: 'Use a valid instruction.',
        },
      ],
    };

    req.flush(mockResponse);
    fixture.detectChanges();
    await fixture.whenStable();

    expect(compiled.textContent).toContain('Dockerfile is invalid: found 1 error.');
    expect(compiled.textContent).toContain('DF003');
    expect(compiled.textContent).toContain("Unknown Dockerfile instruction 'FOO'.");
  });

  it('should show an error when trying to save without a script name', async () => {
    const fixture = TestBed.createComponent(EditorPage);
    await fixture.whenStable();
    const compiled = fixture.nativeElement as HTMLElement;

    const saveBtn = compiled.querySelector('button[data-testid="save-btn"]') as HTMLButtonElement;
    saveBtn.click();
    fixture.detectChanges();
    await fixture.whenStable();

    expect(compiled.querySelector('[data-testid="save-error"]')?.textContent).toContain(
      'Please enter a name'
    );
  });

  it('should save a Docker script to the API and show confirmation', async () => {
    const fixture = TestBed.createComponent(EditorPage);
    await fixture.whenStable();
    const compiled = fixture.nativeElement as HTMLElement;

    const nameInput = compiled.querySelector(
      'input[data-testid="script-name-input"]'
    ) as HTMLInputElement;
    nameInput.value = 'My Dotnet API';
    nameInput.dispatchEvent(new Event('input'));

    const saveBtn = compiled.querySelector('button[data-testid="save-btn"]') as HTMLButtonElement;
    saveBtn.click();

    const req = httpMock.expectOne('/api/dockerfiles');
    expect(req.request.method).toBe('POST');
    expect(req.request.body.name).toBe('My Dotnet API');
    expect(req.request.body.script).toContain('FROM mcr.microsoft.com/dotnet/sdk:10.0');

    const savedResponse: SavedDockerScript = {
      id: 42,
      name: 'My Dotnet API',
      script: req.request.body.script,
      createdAtUtc: '2026-12-01T15:00:00Z',
    };
    req.flush(savedResponse);
    fixture.detectChanges();
    await fixture.whenStable();

    expect(compiled.querySelector('[data-testid="save-success"]')?.textContent).toContain(
      'Saved "My Dotnet API" to the database.'
    );
  });
});
