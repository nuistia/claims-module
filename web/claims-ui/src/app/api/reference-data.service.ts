import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable, defer, shareReplay } from 'rxjs';
import { AppConfigService } from '../core/config/app-config.service';
import { ApiPaths } from '../core/constants/api-paths';
import { toHttpParams } from './http-params';
import { CauseOfLossCode, ClaimStatusInfo, PerilCategory, ReserveAuthorityLimits } from './models';

/**
 * Lookup lists (spec s.10.3). They rarely change, so the unfiltered lists are fetched once and
 * shared: `shareReplay(1)` keeps the last answer for every later subscriber. A failed request is
 * not kept, so the next subscriber tries again. `defer` builds each request only when it is first
 * subscribed, after config.json has given the API address.
 */
@Injectable({ providedIn: 'root' })
export class ReferenceDataService {
  private readonly _http = inject(HttpClient);
  private readonly _config = inject(AppConfigService);

  private readonly _causeOfLossCodes$ = defer(() => this.fetchCauseOfLossCodes()).pipe(
    shareReplay(1),
  );
  private readonly _claimStatuses$ = defer(() =>
    this._http.get<ClaimStatusInfo[]>(this._config.apiUrl(ApiPaths.claimStatuses)),
  ).pipe(shareReplay(1));
  private readonly _reserveAuthority$ = defer(() =>
    this._http.get<ReserveAuthorityLimits>(this._config.apiUrl(ApiPaths.reserveAuthority)),
  ).pipe(shareReplay(1));

  /** Active cause of loss codes, all of them or one peril category's. */
  causeOfLossCodes(perilCategory?: PerilCategory): Observable<CauseOfLossCode[]> {
    return perilCategory ? this.fetchCauseOfLossCodes(perilCategory) : this._causeOfLossCodes$;
  }

  /** Every claim status with its valid next statuses and the role each move needs. */
  claimStatuses(): Observable<ClaimStatusInfo[]> {
    return this._claimStatuses$;
  }

  /** The reserve authority limits the API applies, for the authority indicator. */
  reserveAuthority(): Observable<ReserveAuthorityLimits> {
    return this._reserveAuthority$;
  }

  private fetchCauseOfLossCodes(perilCategory?: PerilCategory): Observable<CauseOfLossCode[]> {
    return this._http.get<CauseOfLossCode[]>(this._config.apiUrl(ApiPaths.causeOfLossCodes), {
      params: toHttpParams({ perilCategory }),
    });
  }
}
