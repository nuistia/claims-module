import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { AppConfigService } from '../core/config/app-config.service';
import { ApiPaths } from '../core/constants/api-paths';
import { toHttpParams } from './http-params';
import { Guid, Policy } from './models';

/** Simulated policies (spec s.6, s.10.3) for the FNOL policy search. */
@Injectable({ providedIn: 'root' })
export class PoliciesService {
  private readonly _http = inject(HttpClient);
  private readonly _config = inject(AppConfigService);

  /** Policies whose number or client name contains the term. */
  search(term: string): Observable<Policy[]> {
    return this._http.get<Policy[]>(this._config.apiUrl(ApiPaths.policiesSearch), {
      params: toHttpParams({ q: term.trim() }),
    });
  }

  coverage(id: Guid): Observable<Policy> {
    return this._http.get<Policy>(this._config.apiUrl(`${ApiPaths.policies}/${id}/coverage`));
  }
}
