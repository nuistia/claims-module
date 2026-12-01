import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { HttpHeaders } from '../core/constants/http-headers';
import { ClaimsService } from './claims.service';
import { CreateClaimCommand } from './models';

describe('ClaimsService', () => {
  let service: ClaimsService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    service = TestBed.inject(ClaimsService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('lists claims with the filters as query parameters (spec s.10.1)', () => {
    service.list({ status: ['Draft', 'Open'], search: 'CLM', page: 2, pageSize: 25 }).subscribe();

    const request = http.expectOne((r) => r.url === '/api/claims');
    expect(request.request.method).toBe('GET');
    expect(request.request.params.getAll('status')).toEqual(['Draft', 'Open']);
    expect(request.request.params.get('search')).toBe('CLM');
    expect(request.request.params.get('page')).toBe('2');
    request.flush({ items: [], page: 2, pageSize: 25, totalCount: 0, totalPages: 0 });
  });

  it('sends the idempotency key with Create Claim (decisions.md F9)', () => {
    const command = {
      policyId: null,
      parties: [],
      riskObjects: [],
    } as unknown as CreateClaimCommand;

    service.create(command, 'key-1').subscribe();

    const request = http.expectOne('/api/claims');
    expect(request.request.method).toBe('POST');
    expect(request.request.headers.get(HttpHeaders.idempotencyKey)).toBe('key-1');
    expect(request.request.body).toBe(command);
    request.flush({});
  });

  it('posts the no-save intake check without an idempotency key (decisions.md F2)', () => {
    const command = {
      policyId: null,
      parties: [],
      riskObjects: [],
    } as unknown as CreateClaimCommand;

    service.checkIntake(command).subscribe();

    const request = http.expectOne('/api/claims/intake-check');
    expect(request.request.method).toBe('POST');
    expect(request.request.headers.has(HttpHeaders.idempotencyKey)).toBe(false);
    expect(request.request.body).toBe(command);
    request.flush([]);
  });

  it('puts the status change on the status route', () => {
    service.changeStatus('c1', { targetStatus: 'Closed', reason: 'Paid' }).subscribe();

    const request = http.expectOne('/api/claims/c1/status');
    expect(request.request.method).toBe('PUT');
    expect(request.request.body).toEqual({ targetStatus: 'Closed', reason: 'Paid' });
    request.flush(null);
  });

  it('waives a validation issue with its reason', () => {
    service.waiveIssue('c1', 'i1', 'Checked by phone').subscribe();

    const request = http.expectOne('/api/claims/c1/validation-issues/i1/waive');
    expect(request.request.body).toEqual({ reason: 'Checked by phone' });
    request.flush(null);
  });
});
