import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { App } from './app';
import { ValidateDockerfileResponse } from './dockerfile-validation.service';

describe('App', () => {
  let httpMock: HttpTestingController;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [App],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    }).compileComponents();

    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    httpMock.verify();
  });

  it('should create the app', () => {
    const fixture = TestBed.createComponent(App);
    const app = fixture.componentInstance;
    expect(app).toBeTruthy();
  });

  it('should render title and Validate button', async () => {
    const fixture = TestBed.createComponent(App);
    await fixture.whenStable();
    const compiled = fixture.nativeElement as HTMLElement;
    expect(compiled.querySelector('h1')?.textContent).toContain('Docker Helper');
    expect(compiled.querySelector('button[data-testid="validate-btn"]')?.textContent).toContain(
      'Validate'
    );
  });

  it('should send Dockerfile script to validation API and render results', async () => {
    const fixture = TestBed.createComponent(App);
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
});
