import { HttpClient, HttpHeaders as NgHttpHeaders } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { AppConfigService } from '../core/config/app-config.service';
import { ApiPaths } from '../core/constants/api-paths';
import { HttpHeaders } from '../core/constants/http-headers';
import { toHttpParams } from './http-params';
import {
  AddedParty,
  AuditEntry,
  ChangeStatusRequest,
  ClaimDetail,
  ClaimSummary,
  CreateClaimCommand,
  Guid,
  IntakeIssue,
  ListClaimsQuery,
  NewClaimParty,
  PagedResult,
  ValidationIssue,
} from './models';

/** Claims (spec s.10.1): FNOL intake, the dashboard list, the detail and changes after intake. */
@Injectable({ providedIn: 'root' })
export class ClaimsService {
  private readonly _http = inject(HttpClient);
  private readonly _config = inject(AppConfigService);

  list(query: ListClaimsQuery = {}): Observable<PagedResult<ClaimSummary>> {
    return this._http.get<PagedResult<ClaimSummary>>(this.url(), { params: toHttpParams(query) });
  }

  get(id: Guid): Observable<ClaimDetail> {
    return this._http.get<ClaimDetail>(this.url(id));
  }

  /**
   * Creates a Draft claim. The same idempotency key on a retry returns the first claim instead of
   * creating a second one (decisions.md F9).
   */
  create(command: CreateClaimCommand, idempotencyKey: string): Observable<ClaimDetail> {
    const headers = new NgHttpHeaders({ [HttpHeaders.idempotencyKey]: idempotencyKey });
    return this._http.post<ClaimDetail>(this.url(), command, { headers });
  }

  /**
   * Runs the intake checks on the form data without saving (decisions.md F2): the issues the new
   * claim would get, for the warnings dialog before Create Claim.
   */
  checkIntake(command: CreateClaimCommand): Observable<IntakeIssue[]> {
    return this._http.post<IntakeIssue[]>(this.url(ApiPaths.intakeCheck), command);
  }

  auditLog(id: Guid, page: number, pageSize: number): Observable<PagedResult<AuditEntry>> {
    return this._http.get<PagedResult<AuditEntry>>(this.url(id, 'audit'), {
      params: toHttpParams({ page, pageSize }),
    });
  }

  /** Runs the intake checks again and returns all of the claim's validation issues. */
  validate(id: Guid): Observable<ValidationIssue[]> {
    return this._http.post<ValidationIssue[]>(this.url(id, 'validate'), null);
  }

  addParty(id: Guid, party: NewClaimParty): Observable<AddedParty> {
    return this._http.post<AddedParty>(this.url(id, 'parties'), party);
  }

  removeParty(id: Guid, partyId: Guid): Observable<void> {
    return this._http.delete<void>(this.url(id, 'parties', partyId));
  }

  linkPolicy(id: Guid, policyId: Guid): Observable<void> {
    return this._http.put<void>(this.url(id, 'policy'), { policyId });
  }

  updateNotes(id: Guid, notes: string | null): Observable<void> {
    return this._http.put<void>(this.url(id, 'notes'), { notes });
  }

  acknowledgeIssue(id: Guid, issueId: Guid): Observable<void> {
    return this._http.post<void>(this.url(id, 'validation-issues', issueId, 'acknowledge'), null);
  }

  waiveIssue(id: Guid, issueId: Guid, reason: string): Observable<void> {
    return this._http.post<void>(this.url(id, 'validation-issues', issueId, 'waive'), { reason });
  }

  changeStatus(id: Guid, request: ChangeStatusRequest): Observable<void> {
    return this._http.put<void>(this.url(id, 'status'), request);
  }

  private url(...segments: string[]): string {
    return this._config.apiUrl([ApiPaths.claims, ...segments].join('/'));
  }
}
