import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { ReferenceDataService } from './reference-data.service';

describe('ReferenceDataService', () => {
  let service: ReferenceDataService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    service = TestBed.inject(ReferenceDataService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('fetches the reserve authority limits once for every subscriber', () => {
    const limits = {
      autoApprovalLimit: 10000,
      supervisorLimit: 100000,
      claimTotalLimit: 1e7,
      currency: 'USD',
    };
    const received: unknown[] = [];

    service.reserveAuthority().subscribe((l) => received.push(l));
    http.expectOne('/api/reference/reserve-authority').flush(limits);
    service.reserveAuthority().subscribe((l) => received.push(l));

    http.expectNone('/api/reference/reserve-authority');
    expect(received).toEqual([limits, limits]);
  });

  it('tries again after a failed request', () => {
    service.claimStatuses().subscribe({ error: () => undefined });
    http
      .expectOne('/api/reference/claim-statuses')
      .flush(null, { status: 500, statusText: 'Error' });

    service.claimStatuses().subscribe();
    http.expectOne('/api/reference/claim-statuses').flush([]);
  });

  it('filters cause of loss codes by peril category without caching the filtered list', () => {
    service.causeOfLossCodes('Weather').subscribe();

    const request = http.expectOne((r) => r.url === '/api/reference/cause-of-loss-codes');
    expect(request.request.params.get('perilCategory')).toBe('Weather');
    request.flush([]);
  });
});
