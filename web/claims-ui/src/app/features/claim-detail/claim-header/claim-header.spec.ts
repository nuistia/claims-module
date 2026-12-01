import { Clipboard } from '@angular/cdk/clipboard';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { MatDialog } from '@angular/material/dialog';
import { of } from 'rxjs';
import { ClaimsService } from '../../../api/claims.service';
import {
  ChangeStatusRequest,
  ClaimDetail,
  ClaimReserves,
  ClaimStatus,
  ClaimStatusInfo,
  UserRole,
} from '../../../api/models';
import { ReferenceDataService } from '../../../api/reference-data.service';
import { ReservesService } from '../../../api/reserves.service';
import { AuthService } from '../../../core/auth/auth.service';
import { ClaimDetailLabels } from '../../../core/constants/claim-detail';
import { SlaMarkerLabels } from '../../../core/constants/display-labels';
import { NotificationService } from '../../../core/notifications/notification.service';
import { StatusOption } from '../claim-detail-rules';
import {
  StatusChangeDialogData,
  StatusChangeDialogResult,
} from '../status-change-dialog/status-change-dialog';
import { claimDetail, fakeState } from '../testing';
import { ClaimHeader } from './claim-header';

const Statuses: ClaimStatusInfo[] = [
  {
    status: 'Open',
    nextStatuses: [
      { status: 'UnderInvestigation', requiredRole: 'Handler' },
      { status: 'Closed', requiredRole: 'Handler' },
    ],
  },
  { status: 'Closed', nextStatuses: [{ status: 'Reopened', requiredRole: 'Supervisor' }] },
];

interface HeaderApi {
  options(): StatusOption[];
  changeStatus(target: ClaimStatus): void;
  copyNumber(): void;
}

describe('ClaimHeader', () => {
  let dialogs: StatusChangeDialogData[];
  let dialogResult: StatusChangeDialogResult | undefined;
  let requests: ChangeStatusRequest[];
  let successes: string[];
  let copied: string[];

  async function render(claim: ClaimDetail, role: UserRole = 'Handler') {
    dialogs = [];
    requests = [];
    successes = [];
    copied = [];
    const { state, provider } = fakeState();
    const reserves = {
      components: [{ currentAmount: 250 }],
      transactions: [],
    } as unknown as ClaimReserves;
    TestBed.configureTestingModule({
      providers: [
        provider,
        { provide: ReferenceDataService, useValue: { claimStatuses: () => of(Statuses) } },
        { provide: AuthService, useValue: { role: signal(role) } },
        { provide: ReservesService, useValue: { get: () => of(reserves) } },
        {
          provide: ClaimsService,
          useValue: {
            changeStatus: (_: string, request: ChangeStatusRequest) => {
              requests.push(request);
              return of(undefined);
            },
          },
        },
        {
          provide: MatDialog,
          useValue: {
            open: (_: unknown, config: { data: StatusChangeDialogData }) => {
              dialogs.push(config.data);
              return { afterClosed: () => of(dialogResult) };
            },
          },
        },
        {
          provide: Clipboard,
          useValue: { copy: (text: string) => copied.push(text) > 0 },
        },
        {
          provide: NotificationService,
          useValue: { success: (m: string) => successes.push(m), info: vi.fn() },
        },
      ],
    });
    const fixture = TestBed.createComponent(ClaimHeader);
    fixture.componentRef.setInput('claim', claim);
    await fixture.whenStable();
    return {
      element: fixture.nativeElement as HTMLElement,
      header: fixture.componentInstance as unknown as HeaderApi,
      state,
    };
  }

  beforeEach(() => {
    dialogResult = { reason: null, confirmOpenReserves: false };
  });

  it('shows the claim number, policy, client, cause and handler', async () => {
    const { element } = await render(claimDetail());

    expect(element.querySelector('h1')?.textContent).toBe('CLM-2025-0000001');
    const facts = element.querySelector('.facts')?.textContent ?? '';
    expect(facts).toContain('POL-2024-001001');
    expect(facts).toContain('Meridian Transport LLC');
    expect(facts).toContain('Vehicle Collision');
    expect(facts).toContain('Hanna Handler');
  });

  it('shows "No policy linked", "Unassigned" and the SLA marker when they apply', async () => {
    const { element } = await render(
      claimDetail({
        policyNumber: null,
        assignedHandlerName: null,
        isSlaBreached: true,
      }),
    );

    const facts = element.querySelector('.facts')?.textContent ?? '';
    expect(facts).toContain(ClaimDetailLabels.noPolicy);
    expect(facts).toContain(ClaimDetailLabels.unassigned);
    expect(element.querySelector('.sla')?.textContent?.trim()).toBe(SlaMarkerLabels.text);
  });

  it('copies the claim number', async () => {
    const { header } = await render(claimDetail());

    header.copyNumber();

    expect(copied).toEqual(['CLM-2025-0000001']);
  });

  it('offers the valid next statuses, disabling a move the role cannot make', async () => {
    const open = await render(claimDetail());
    expect(open.header.options().map((o) => o.status)).toEqual(['UnderInvestigation', 'Closed']);

    TestBed.resetTestingModule();
    const closed = await render(claimDetail({ status: 'Closed' }), 'Handler');
    expect(closed.header.options()).toEqual([
      { status: 'Reopened', requiredRole: 'Supervisor', allowed: false },
    ]);
  });

  it('changes the status after confirmation, then reloads', async () => {
    const { header, state } = await render(claimDetail());

    header.changeStatus('UnderInvestigation');

    expect(dialogs[0]).toMatchObject({ target: 'UnderInvestigation', checks: null });
    expect(requests).toEqual([
      { targetStatus: 'UnderInvestigation', reason: null, confirmOpenReserves: false },
    ]);
    expect(successes).toEqual(['Status changed to Under investigation.']);
    expect(state.reload).toHaveBeenCalled();
  });

  it('loads the reserves for the closing checklist and sends the CC-04 confirmation', async () => {
    dialogResult = { reason: 'Final payment pending', confirmOpenReserves: true };
    const { header } = await render(claimDetail());

    header.changeStatus('Closed');

    const openReserves = dialogs[0].checks?.find((c) => c.id === 'openReserves');
    expect(openReserves?.passed).toBe(false);
    expect(requests).toEqual([
      { targetStatus: 'Closed', reason: 'Final payment pending', confirmOpenReserves: true },
    ]);
  });

  it('sends nothing when the dialog is cancelled', async () => {
    dialogResult = undefined;
    const { header, state } = await render(claimDetail());

    header.changeStatus('Closed');

    expect(requests).toEqual([]);
    expect(state.reload).not.toHaveBeenCalled();
  });
});
