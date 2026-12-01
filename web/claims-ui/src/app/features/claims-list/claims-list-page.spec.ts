import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { Observable, of } from 'rxjs';
import { ClaimsService } from '../../api/claims.service';
import { ClaimSummary, ListClaimsQuery, PagedResult } from '../../api/models';
import { ReferenceDataService } from '../../api/reference-data.service';
import { ClaimsListLabels } from '../../core/constants/claims-list';
import { SlaMarkerLabels } from '../../core/constants/display-labels';
import { ClaimsListPage } from './claims-list-page';

const Claim: ClaimSummary = {
  id: 'c1',
  claimNumber: 'CLM-2025-0000001',
  policyNumber: 'POL-2024-001001',
  clientName: 'Meridian Transport LLC',
  lossDate: '2025-06-15T10:00:00+00:00',
  causeOfLossCode: 'COL-AUTO',
  causeOfLossName: 'Vehicle Collision',
  status: 'Open',
  severity: 'Standard',
  reportedDate: '2025-06-16T10:00:00+00:00',
  assignedHandlerId: 'u1',
  assignedHandlerName: 'Claims Handler',
  totalReserves: 12_500,
  lastUpdatedAt: '2025-06-16T10:00:00+00:00',
  isSlaBreached: true,
};

function pageOf(items: ClaimSummary[], totalCount = items.length): PagedResult<ClaimSummary> {
  return { items, page: 1, pageSize: 20, totalCount, totalPages: Math.ceil(totalCount / 20) };
}

describe('ClaimsListPage', () => {
  let queries: ListClaimsQuery[];

  async function render(url: string, result: PagedResult<ClaimSummary>): Promise<HTMLElement> {
    queries = [];
    TestBed.configureTestingModule({
      providers: [
        provideRouter([{ path: 'claims', component: ClaimsListPage }]),
        {
          provide: ClaimsService,
          useValue: {
            list: (query: ListClaimsQuery): Observable<PagedResult<ClaimSummary>> => {
              queries.push(query);
              return of(result);
            },
          },
        },
        { provide: ReferenceDataService, useValue: { causeOfLossCodes: () => of([]) } },
      ],
    });
    await TestBed.inject(Router).navigateByUrl(url);
    const fixture = TestBed.createComponent(ClaimsListPage);
    await fixture.whenStable();
    return fixture.nativeElement as HTMLElement;
  }

  it('loads the page the URL asks for (spec s.11.1)', async () => {
    await render('/claims?status=Open&assignedHandler=hand&page=2&pageSize=50', pageOf([Claim]));

    expect(queries.at(-1)).toMatchObject({
      status: ['Open'],
      assignedHandler: 'hand',
      page: 2,
      pageSize: 50,
    });
  });

  it('shows one row per claim with the spec columns, the total and the SLA marker', async () => {
    const element = await render('/claims', pageOf([Claim], 128));

    const cells = [...element.querySelectorAll('td')].map((c) => c.textContent?.trim());
    expect(cells[0]).toBe('CLM-2025-0000001');
    expect(cells).toContain('POL-2024-001001');
    expect(cells).toContain('Meridian Transport LLC');
    expect(cells).toContain('Vehicle Collision');
    expect(cells).toContain('$12,500.00');
    expect(element.querySelector('app-status-badge')?.textContent?.trim()).toBe('Open');
    expect(element.querySelector('.sla')?.textContent?.trim()).toBe(SlaMarkerLabels.text);
    expect(element.querySelector('.count')?.textContent?.trim()).toBe('128 claims');
  });

  it('opens the claim detail when a row is clicked, remembering the list URL', async () => {
    const element = await render('/claims?status=Open', pageOf([Claim]));
    const router = TestBed.inject(Router);
    const navigate = vi.spyOn(router, 'navigate').mockResolvedValue(true);

    element.querySelector<HTMLElement>('tr.row')!.click();

    expect(navigate).toHaveBeenCalledWith(['/', 'claims', 'c1'], {
      state: { returnUrl: '/claims?status=Open' },
    });
  });

  it('shows the filtered empty state with a Clear filters button', async () => {
    const element = await render('/claims?status=Closed', pageOf([]));

    expect(element.querySelector('table')).toBeNull();
    expect(element.querySelector('.empty-title')?.textContent?.trim()).toBe(
      ClaimsListLabels.emptyFiltered,
    );
    expect(element.querySelector('.empty button')?.textContent?.trim()).toBe(
      ClaimsListLabels.clearFilters,
    );
  });

  it('shows the first-claim empty state when there are no filters', async () => {
    const element = await render('/claims', pageOf([]));

    expect(element.querySelector('.empty-title')?.textContent?.trim()).toBe(
      ClaimsListLabels.emptyAll,
    );
  });
});
