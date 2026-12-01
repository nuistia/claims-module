import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { AppConfigService } from '../core/config/app-config.service';
import { ApiPaths } from '../core/constants/api-paths';
import { AccessToken, CurrentUser } from './models';

/** Mock sign-in (spec s.3, s.11.4): a signed JWT for a seeded user, without a password. */
@Injectable({ providedIn: 'root' })
export class AuthApiService {
  private readonly _http = inject(HttpClient);
  private readonly _config = inject(AppConfigService);

  getToken(userName: string): Observable<AccessToken> {
    return this._http.post<AccessToken>(this._config.apiUrl(ApiPaths.authToken), { userName });
  }

  me(): Observable<CurrentUser> {
    return this._http.get<CurrentUser>(this._config.apiUrl(ApiPaths.authMe));
  }
}
