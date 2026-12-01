import {
  HttpClient,
  HttpErrorResponse,
  provideHttpClient,
  withInterceptors,
} from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { of } from 'rxjs';
import { AuthService } from '../auth/auth.service';
import { ErrorMessages } from '../constants/error-messages';
import { HttpHeaders } from '../constants/http-headers';
import { NotificationService } from '../notifications/notification.service';
import { authInterceptor } from './auth.interceptor';
import { correlationIdInterceptor } from './correlation-id.interceptor';
import { errorInterceptor, errorMessage, errorSeverity } from './error.interceptor';

const GuidPattern = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i;

describe('HTTP interceptors', () => {
  let http: HttpClient;
  let backend: HttpTestingController;
  const notifications = { show: vi.fn() };
  const auth = { validToken: vi.fn(() => of('jwt')) };

  beforeEach(() => {
    notifications.show.mockClear();
    auth.validToken.mockClear();
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(
          withInterceptors([errorInterceptor, correlationIdInterceptor, authInterceptor]),
        ),
        provideHttpClientTesting(),
        { provide: NotificationService, useValue: notifications },
        { provide: AuthService, useValue: auth },
      ],
    });
    http = TestBed.inject(HttpClient);
    backend = TestBed.inject(HttpTestingController);
  });

  afterEach(() => backend.verify());

  describe('authInterceptor', () => {
    it('adds the Bearer token to API requests (spec s.11.4)', () => {
      http.get('/api/claims').subscribe();

      const request = backend.expectOne('/api/claims');
      expect(request.request.headers.get(HttpHeaders.authorization)).toBe('Bearer jwt');
      request.flush([]);
    });

    it('sends the token request without a token', () => {
      http.post('/api/auth/token', { userName: 'handler' }).subscribe();

      const request = backend.expectOne('/api/auth/token');
      expect(request.request.headers.has(HttpHeaders.authorization)).toBe(false);
      expect(auth.validToken).not.toHaveBeenCalled();
      request.flush({});
    });
  });

  describe('correlationIdInterceptor', () => {
    it('gives each request a new GUID', () => {
      http.get('/api/a').subscribe();
      http.get('/api/b').subscribe();

      const a = backend.expectOne('/api/a').request.headers.get(HttpHeaders.correlationId);
      const b = backend.expectOne('/api/b').request.headers.get(HttpHeaders.correlationId);
      expect(a).toMatch(GuidPattern);
      expect(b).toMatch(GuidPattern);
      expect(a).not.toBe(b);
    });

    it('keeps an id the caller set', () => {
      http.get('/api/a', { headers: { [HttpHeaders.correlationId]: 'given' } }).subscribe();

      const request = backend.expectOne('/api/a');
      expect(request.request.headers.get(HttpHeaders.correlationId)).toBe('given');
      request.flush({});
    });
  });

  describe('errorInterceptor', () => {
    it('shows a 422 as a warning snackbar and still fails for the caller (spec s.10.4)', () => {
      let failed = false;
      http.post('/api/claims', {}).subscribe({ error: () => (failed = true) });

      backend.expectOne('/api/claims').flush(
        {
          type: 'ValidationError',
          title: 'One or more validation errors occurred.',
          status: 422,
          errors: { LossDate: ['Loss date cannot be in the future.'] },
        },
        { status: 422, statusText: 'Unprocessable Entity' },
      );

      expect(notifications.show).toHaveBeenCalledWith(
        'Loss date cannot be in the future.',
        'warning',
      );
      expect(failed).toBe(true);
    });

    it('shows a server error as an error snackbar', () => {
      http.get('/api/claims').subscribe({ error: () => undefined });

      backend.expectOne('/api/claims').flush(null, { status: 500, statusText: 'Server Error' });

      expect(notifications.show).toHaveBeenCalledWith(ErrorMessages.server, 'error');
    });
  });
});

describe('errorMessage', () => {
  function response(status: number, error: unknown = null): HttpErrorResponse {
    return new HttpErrorResponse({ status, error });
  }

  it('names a network failure', () => {
    expect(errorMessage(response(0))).toBe(ErrorMessages.network);
  });

  it('shows the first message and how many more there are', () => {
    const body = {
      title: 'One or more validation errors occurred.',
      status: 422,
      errors: { LossDate: ['A'], ClaimParties: ['B', 'C'] },
    };
    expect(errorMessage(response(422, body))).toBe('A (+2 more)');
  });

  it('falls back to a text for the status when the body has no messages', () => {
    expect(errorMessage(response(403))).toBe(ErrorMessages.forbidden);
    expect(errorMessage(response(409))).toBe(ErrorMessages.conflict);
  });

  it('uses the problem title when there is no text for the status', () => {
    expect(errorMessage(response(418, { title: 'Teapot', status: 418 }))).toBe('Teapot');
  });
});

describe('errorSeverity', () => {
  it.each([
    [400, 'warning'],
    [409, 'warning'],
    [422, 'warning'],
    [401, 'error'],
    [403, 'error'],
    [404, 'error'],
    [500, 'error'],
    [0, 'error'],
  ] as const)('%i is a %s', (status, severity) => {
    expect(errorSeverity(status)).toBe(severity);
  });
});
