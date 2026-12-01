import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { of } from 'rxjs';
import { ClaimsService } from '../../../api/claims.service';
import { AuditEntry, PagedResult } from '../../../api/models';
import { AuditDefaultPageSize, AuditLabels } from '../../../core/constants/audit-log';
import { claimDetail } from '../testing';
import { AuditTab } from './audit-tab';

function entry(overrides: Partial<AuditEntry>): AuditEntry {
  return {
    id: 'a1',
    eventType: 'CLAIM_CREATED',
    description: 'Claim created',
    oldValue: null,
    newValue: null,
    relatedEntityId: null,
    relatedEntityType: null,
    correlationId: null,
    createdAt: '2025-06-15T10:00:00Z',
    createdByUserId: 'u1',
    createdByName: 'Claims Handler',
    ...overrides,
  };
}

describe('AuditTab', () => {
  let requests: [string, number, number][];

  async function render(items: AuditEntry[], totalCount = items.length) {
    requests = [];
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        {
          provide: ClaimsService,
          useValue: {
            auditLog: (id: string, page: number, pageSize: number) => {
              requests.push([id, page, pageSize]);
              const result: PagedResult<AuditEntry> = {
                items,
                page,
                pageSize,
                totalCount,
                totalPages: Math.ceil(totalCount / pageSize),
              };
              return of(result);
            },
          },
        },
      ],
    });
    const fixture = TestBed.createComponent(AuditTab);
    fixture.componentRef.setInput('claim', claimDetail());
    await fixture.whenStable();
    return { element: fixture.nativeElement as HTMLElement, fixture };
  }

  it('loads the first page with the default page size', async () => {
    await render([]);

    expect(requests).toEqual([['c1', 1, AuditDefaultPageSize]]);
  });

  // Spec s.11.3 tab 5: timestamp, event type badge, description, user, related entity link.
  it('shows each entry with its badge, user and related link', async () => {
    const { element } = await render([
      entry({
        id: 'a2',
        eventType: 'PARTY_ADDED',
        description: 'Witness added',
        relatedEntityType: 'ClaimParty',
        relatedEntityId: 'p1',
      }),
      entry({
        id: 'a1',
        eventType: 'SLA_BREACH_DETECTED',
        createdByUserId: null,
        createdByName: null,
      }),
    ]);

    const rows = element.querySelectorAll('.entry');
    expect(rows[0].querySelector('.pill')?.textContent).toBe('Party added');
    expect(rows[0].querySelector('.meta')?.textContent).toContain('Claims Handler');
    expect(rows[0].querySelector('a')?.getAttribute('href')).toContain('tab=parties');
    expect(rows[1].querySelector('.pill')?.textContent).toBe('SLA breach detected');
    expect(rows[1].querySelector('.meta')?.textContent?.trim()).toBe(AuditLabels.system);
    expect(rows[1].querySelector('a')).toBeNull();
  });

  it('has no edit or delete actions', async () => {
    const { element } = await render([entry({})]);

    expect(element.querySelectorAll('.entry button')).toHaveLength(0);
  });

  it('shows the empty state', async () => {
    const { element } = await render([]);

    expect(element.querySelector('.empty')?.textContent).toBe(AuditLabels.noEntries);
  });
});
