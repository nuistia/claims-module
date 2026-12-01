import { DOCUMENT } from '@angular/common';
import { Injectable, computed, inject, signal } from '@angular/core';
import { Observable, finalize, map, of, shareReplay, tap } from 'rxjs';
import { AuthApiService } from '../../api/auth-api.service';
import { AccessToken, UserRole } from '../../api/models';
import { StorageKeys } from '../constants/storage-keys';
import { DefaultMockUser, MockUser, MockUsers } from './mock-users';
import { roleCovers } from './roles';

/** A token this close to its expiry is renewed before it is sent. */
const TokenRenewalMarginMs = 30_000;

/**
 * Mock authentication (spec s.3, s.11.4; decisions.md F4). The picked user is one of the
 * hard-coded {@link MockUsers}; its token comes from the API's token endpoint and is kept in memory
 * only. The interceptor asks {@link validToken} before each request, which signs in again when the
 * token is missing or about to expire, so a reload or a long pause needs no extra step.
 */
@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly _api = inject(AuthApiService);
  private readonly _document = inject(DOCUMENT);

  private readonly _user = signal<MockUser>(this.initialUser());
  private readonly _session = signal<AccessToken | null>(null);
  private readonly _signingIn = signal(false);
  private _pendingSignIn: Observable<string> | null = null;

  readonly users = MockUsers;
  /** The picked user, shown in the header. */
  readonly user = this._user.asReadonly();
  readonly role = computed<UserRole>(() => this._user().role);
  /** The signed-in user's id, once the API has answered; used to spot one's own transactions. */
  readonly userId = computed(() => this._session()?.user.id ?? null);
  readonly signingIn = this._signingIn.asReadonly();

  /** True when the user's role is at least `role` (Handler < Supervisor < Manager). */
  hasRole(role: UserRole): boolean {
    return roleCovers(this.role(), role);
  }

  /** Switches to another mock user and signs in as them at once. */
  switchUser(userName: string): Observable<string> {
    const user = MockUsers.find((u) => u.userName === userName);
    if (!user) {
      throw new Error(`Unknown mock user "${userName}".`);
    }

    this._user.set(user);
    this._session.set(null);
    this._pendingSignIn = null;
    this.storage()?.setItem(StorageKeys.userName, user.userName);
    return this.validToken();
  }

  /** A token that is still valid, signing in first when needed. */
  validToken(): Observable<string> {
    const session = this._session();
    if (session && !this.expiresSoon(session)) {
      return of(session.accessToken);
    }

    // Requests that arrive while signing in share the one sign-in instead of starting their own.
    this._pendingSignIn ??= this.signIn(this._user().userName);
    return this._pendingSignIn;
  }

  private signIn(userName: string): Observable<string> {
    this._signingIn.set(true);
    const request: Observable<string> = this._api.getToken(userName).pipe(
      tap((token) => {
        // A switch while this request was running wins: drop the stale answer.
        if (this._user().userName === userName) {
          this._session.set(token);
        }
      }),
      map((token) => token.accessToken),
      finalize(() => {
        // Only this sign-in's own entry is cleared; a newer one may have replaced it.
        if (this._pendingSignIn === request) {
          this._pendingSignIn = null;
        }
        this._signingIn.set(this._pendingSignIn !== null);
      }),
      shareReplay(1),
    );
    return request;
  }

  private expiresSoon(session: AccessToken): boolean {
    return Date.parse(session.expiresAt) - Date.now() < TokenRenewalMarginMs;
  }

  private initialUser(): MockUser {
    const stored = this.storage()?.getItem(StorageKeys.userName);
    return MockUsers.find((u) => u.userName === stored) ?? DefaultMockUser;
  }

  private storage(): Storage | undefined {
    return this._document.defaultView?.localStorage;
  }
}
