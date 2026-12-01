import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { AccessToken } from '../../api/models';
import { StorageKeys } from '../constants/storage-keys';
import { AuthService } from './auth.service';
import { roleCovers } from './roles';

const OneHourMs = 3_600_000;

function token(
  userName: string,
  role: AccessToken['user']['role'],
  expiresInMs = OneHourMs,
): AccessToken {
  return {
    accessToken: `token-${userName}`,
    expiresAt: new Date(Date.now() + expiresInMs).toISOString(),
    user: { id: `id-${userName}`, userName, displayName: userName, email: '', role },
  };
}

describe('AuthService', () => {
  let http: HttpTestingController;

  beforeEach(() => {
    localStorage.clear();
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('starts as the handler on a first visit (spec s.11.4)', () => {
    const auth = TestBed.inject(AuthService);
    expect(auth.user().userName).toBe('handler');
    expect(auth.role()).toBe('Handler');
  });

  it('signs in through the token endpoint, then reuses the token', () => {
    const auth = TestBed.inject(AuthService);
    const tokens: string[] = [];

    auth.validToken().subscribe((t) => tokens.push(t));
    const request = http.expectOne('/api/auth/token');
    expect(request.request.body).toEqual({ userName: 'handler' });
    request.flush(token('handler', 'Handler'));
    auth.validToken().subscribe((t) => tokens.push(t));

    expect(tokens).toEqual(['token-handler', 'token-handler']);
    expect(auth.userId()).toBe('id-handler');
  });

  it('shares one sign-in between requests that arrive together', () => {
    const auth = TestBed.inject(AuthService);
    const tokens: string[] = [];

    auth.validToken().subscribe((t) => tokens.push(t));
    auth.validToken().subscribe((t) => tokens.push(t));
    http.expectOne('/api/auth/token').flush(token('handler', 'Handler'));

    expect(tokens).toEqual(['token-handler', 'token-handler']);
  });

  it('signs in again when the token is about to expire', () => {
    const auth = TestBed.inject(AuthService);
    auth.validToken().subscribe();
    http.expectOne('/api/auth/token').flush(token('handler', 'Handler', 1_000));

    auth.validToken().subscribe();

    http.expectOne('/api/auth/token').flush(token('handler', 'Handler'));
  });

  it('switches user, signs in as them and remembers the choice', () => {
    const auth = TestBed.inject(AuthService);

    auth.switchUser('supervisor').subscribe();
    const request = http.expectOne('/api/auth/token');
    expect(request.request.body).toEqual({ userName: 'supervisor' });
    request.flush(token('supervisor', 'Supervisor'));

    expect(auth.role()).toBe('Supervisor');
    expect(localStorage.getItem(StorageKeys.userName)).toBe('supervisor');
  });

  it('starts as the remembered user', () => {
    localStorage.setItem(StorageKeys.userName, 'manager');
    expect(TestBed.inject(AuthService).role()).toBe('Manager');
  });

  it('rejects an unknown user', () => {
    expect(() => TestBed.inject(AuthService).switchUser('nobody')).toThrow();
  });
});

describe('roleCovers', () => {
  it.each([
    ['Handler', 'Handler', true],
    ['Handler', 'Supervisor', false],
    ['Supervisor', 'Supervisor', true],
    ['Supervisor', 'Manager', false],
    ['Manager', 'Supervisor', true],
    ['Manager', 'Manager', true],
  ] as const)('%s covers %s: %s', (role, required, expected) => {
    expect(roleCovers(role, required)).toBe(expected);
  });
});
