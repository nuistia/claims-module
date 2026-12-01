import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { AppConfigService } from '../core/config/app-config.service';
import { ApiPaths } from '../core/constants/api-paths';
import {
  AdjustReserveRequest,
  ClaimReserves,
  Guid,
  RejectReserveRequest,
  ReserveSubmission,
  ReserveTransaction,
  SubmitReserveRequest,
} from './models';

/** Reserves of a claim (spec s.10.2). Every change is a new transaction; nothing is edited in place. */
@Injectable({ providedIn: 'root' })
export class ReservesService {
  private readonly _http = inject(HttpClient);
  private readonly _config = inject(AppConfigService);

  get(claimId: Guid): Observable<ClaimReserves> {
    return this._http.get<ClaimReserves>(this.url(claimId, 'reserves'));
  }

  submit(claimId: Guid, request: SubmitReserveRequest): Observable<ReserveSubmission> {
    return this._http.post<ReserveSubmission>(this.url(claimId, 'reserves'), request);
  }

  /** Adds an Adjust transaction to the component (the reserve is never updated in place). */
  adjust(
    claimId: Guid,
    reserveId: Guid,
    request: AdjustReserveRequest,
  ): Observable<ReserveSubmission> {
    return this._http.put<ReserveSubmission>(this.url(claimId, 'reserves', reserveId), request);
  }

  approve(claimId: Guid, transactionId: Guid): Observable<ReserveTransaction> {
    return this._http.post<ReserveTransaction>(
      this.url(claimId, 'reserves', transactionId, 'approve'),
      null,
    );
  }

  reject(
    claimId: Guid,
    transactionId: Guid,
    request: RejectReserveRequest,
  ): Observable<ReserveTransaction> {
    return this._http.post<ReserveTransaction>(
      this.url(claimId, 'reserves', transactionId, 'reject'),
      request,
    );
  }

  /** The submitter withdraws their own pending transaction. */
  retract(claimId: Guid, transactionId: Guid): Observable<ReserveTransaction> {
    return this._http.post<ReserveTransaction>(
      this.url(claimId, 'reserves', transactionId, 'retract'),
      null,
    );
  }

  /** Queues a failed GL posting again, with the same idempotency key. */
  retryPosting(claimId: Guid, transactionId: Guid): Observable<ReserveTransaction> {
    return this._http.post<ReserveTransaction>(
      this.url(claimId, 'reserves', transactionId, 'retry-posting'),
      null,
    );
  }

  /** A Manager lets the claim's reserves total more than the claim limit. */
  setLimitOverride(claimId: Guid): Observable<void> {
    return this._http.put<void>(this.url(claimId, 'reserve-limit-override'), null);
  }

  private url(...segments: string[]): string {
    return this._config.apiUrl([ApiPaths.claims, ...segments].join('/'));
  }
}
