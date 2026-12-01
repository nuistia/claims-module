import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { of } from 'rxjs';
import { ClaimsService } from '../../api/claims.service';
import { ReferenceDataService } from '../../api/reference-data.service';
import { ReservesService } from '../../api/reserves.service';
import { ClaimDetailTabLabels } from '../../core/constants/claim-detail';
import { ClaimDetailPage, returnUrlFrom } from './claim-detail-page';
import { claimDetail } from './testing';

describe('ClaimDetailPage', () => {
  async function render(url: string) {
    TestBed.configureTestingModule({
      providers: [
        provideRouter([{ path: 'claims/:id', component: ClaimDetailPage }]),
        {
          provide: ClaimsService,
          useValue: {
            get: () => of(claimDetail()),
            auditLog: () => of({ items: [], page: 1, pageSize: 20, totalCount: 0, totalPages: 0 }),
          },
        },
        { provide: ReferenceDataService, useValue: { claimStatuses: () => of([]) } },
        { provide: ReservesService, useValue: {} },
      ],
    });
    const harness = await RouterTestingHarness.create(url);
    await harness.fixture.whenStable();
    return { element: harness.routeNativeElement! };
  }

  function selectedTab(element: HTMLElement): string | undefined {
    return element.querySelector('[role="tab"][aria-selected="true"]')?.textContent?.trim();
  }

  it('opens the Overview tab by default', async () => {
    const { element } = await render('/claims/c1');

    expect(element.querySelector('h1')?.textContent).toBe('CLM-2025-0000001');
    expect(selectedTab(element)).toBe(ClaimDetailTabLabels.overview);
  });

  it('opens the tab the URL names, so a refresh keeps it', async () => {
    const { element } = await render('/claims/c1?tab=parties');

    expect(selectedTab(element)).toBe(ClaimDetailTabLabels.parties);
  });

  it('opens the Audit Log tab from the URL and loads its first page', async () => {
    const { element } = await render('/claims/c1?tab=audit');

    expect(selectedTab(element)).toBe(ClaimDetailTabLabels.audit);
    expect(element.querySelector('app-audit-tab')).not.toBeNull();
  });

  describe('returnUrlFrom', () => {
    it('returns to the dashboard URL the claim was opened from', () => {
      expect(returnUrlFrom({ returnUrl: '/claims?status=Open&page=2' })).toBe(
        '/claims?status=Open&page=2',
      );
    });

    it('falls back to the dashboard for no state or another URL', () => {
      expect(returnUrlFrom(null)).toBe('/claims');
      expect(returnUrlFrom({})).toBe('/claims');
      expect(returnUrlFrom({ returnUrl: 'https://example.test' })).toBe('/claims');
    });
  });
});
