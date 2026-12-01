import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { of } from 'rxjs';
import { ClaimsService } from '../../api/claims.service';
import { ReferenceDataService } from '../../api/reference-data.service';
import { ReservesService } from '../../api/reserves.service';
import { ClaimDetailLabels, ClaimDetailTabLabels } from '../../core/constants/claim-detail';
import { ClaimDetailPage, returnUrlFrom } from './claim-detail-page';
import { claimDetail } from './testing';

describe('ClaimDetailPage', () => {
  async function render(url: string) {
    TestBed.configureTestingModule({
      providers: [
        provideRouter([{ path: 'claims/:id', component: ClaimDetailPage }]),
        { provide: ClaimsService, useValue: { get: () => of(claimDetail()) } },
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

  it('shows the next-step placeholder on the tabs not built yet', async () => {
    const { element } = await render('/claims/c1?tab=audit');

    expect(element.querySelector('.placeholder')?.textContent).toContain(
      ClaimDetailLabels.comingNext,
    );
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
