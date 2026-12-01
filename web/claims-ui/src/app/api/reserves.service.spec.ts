import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { ReservesService } from './reserves.service';

describe('ReservesService', () => {
  let service: ReservesService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    service = TestBed.inject(ReservesService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('submits a reserve transaction (spec s.10.2)', () => {
    service
      .submit('c1', { component: 'Indemnity', amount: 5000, changeReason: 'Estimate' })
      .subscribe();

    const request = http.expectOne('/api/claims/c1/reserves');
    expect(request.request.method).toBe('POST');
    expect(request.request.body).toEqual({
      component: 'Indemnity',
      amount: 5000,
      changeReason: 'Estimate',
    });
    request.flush({ transaction: {}, warnings: [] });
  });

  it('adjusts with PUT, which adds an Adjust transaction', () => {
    service.adjust('c1', 'r1', { amount: -200, changeReason: 'Lower' }).subscribe();

    const request = http.expectOne('/api/claims/c1/reserves/r1');
    expect(request.request.method).toBe('PUT');
    request.flush({ transaction: {}, warnings: [] });
  });

  it.each([
    ['approve', '/api/claims/c1/reserves/t1/approve'],
    ['retract', '/api/claims/c1/reserves/t1/retract'],
    ['retryPosting', '/api/claims/c1/reserves/t1/retry-posting'],
  ] as const)('%s posts to its route', (action, url) => {
    service[action]('c1', 't1').subscribe();

    const request = http.expectOne(url);
    expect(request.request.method).toBe('POST');
    request.flush({});
  });

  it('rejects with the rejection reason', () => {
    service.reject('c1', 't1', { rejectionReason: 'Too high' }).subscribe();

    const request = http.expectOne('/api/claims/c1/reserves/t1/reject');
    expect(request.request.body).toEqual({ rejectionReason: 'Too high' });
    request.flush({});
  });
});
