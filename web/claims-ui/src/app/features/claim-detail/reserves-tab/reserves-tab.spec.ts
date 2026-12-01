import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { MatDialog } from '@angular/material/dialog';
import { of } from 'rxjs';
import {
  ClaimReserves,
  ReserveSubmission,
  ReserveTransaction,
  UserRole,
} from '../../../api/models';
import { ReservesService } from '../../../api/reserves.service';
import { AuthService } from '../../../core/auth/auth.service';
import { ReserveLabels } from '../../../core/constants/reserves';
import { NotificationService } from '../../../core/notifications/notification.service';
import { ConfirmDialogService } from '../../../shared/confirm-dialog/confirm-dialog.service';
import { claimDetail, fakeState, reserveTransaction } from '../testing';
import { ReservePanelData } from './reserve-panel/reserve-panel';
import { ReservesTab } from './reserves-tab';

const Me = 'u-me';

describe('ReservesTab', () => {
  let approved: string[];
  let panels: ReservePanelData[];
  let panelResult: ReserveSubmission | undefined;
  let notices: { severity: string; message: string }[];

  function reserves(transactions: ReserveTransaction[]): ClaimReserves {
    return {
      totalReserves: 30_000,
      reserveLimitOverride: false,
      components: [
        {
          id: 'r1',
          componentType: 'Indemnity',
          currency: 'USD',
          currentAmount: 30_000,
          pendingAmount: 50_000,
          status: 'Active',
        },
      ],
      transactions,
    };
  }

  async function render(
    transactions: ReserveTransaction[],
    role: UserRole = 'Handler',
    options: { locked?: boolean; policyId?: string | null } = {},
  ) {
    approved = [];
    panels = [];
    notices = [];
    const { state, provider } = fakeState(options.locked);
    TestBed.configureTestingModule({
      providers: [
        provider,
        { provide: AuthService, useValue: { role: signal(role), userId: signal(Me) } },
        {
          provide: ReservesService,
          useValue: {
            get: () => of(reserves(transactions)),
            approve: (_: string, id: string) => {
              approved.push(id);
              return of(reserveTransaction());
            },
          },
        },
        { provide: ConfirmDialogService, useValue: { confirm: () => of({ reason: null }) } },
        {
          provide: MatDialog,
          useValue: {
            open: (_: unknown, config: { data: ReservePanelData }) => {
              panels.push(config.data);
              return { afterClosed: () => of(panelResult) };
            },
          },
        },
        {
          provide: NotificationService,
          useValue: {
            success: (message: string) => notices.push({ severity: 'success', message }),
            warning: (message: string) => notices.push({ severity: 'warning', message }),
          },
        },
      ],
    });
    const fixture = TestBed.createComponent(ReservesTab);
    fixture.componentRef.setInput(
      'claim',
      claimDetail(options.policyId === undefined ? {} : { policyId: options.policyId }),
    );
    await fixture.whenStable();
    const element = fixture.nativeElement as HTMLElement;
    return { element, fixture, state };
  }

  function button(element: HTMLElement, label: string): HTMLButtonElement | undefined {
    return [...element.querySelectorAll('button')].find((b) =>
      b.textContent?.trim().endsWith(label),
    );
  }

  const pendingByOther = reserveTransaction({
    id: 't-pending',
    approvalStatus: 'PendingApproval',
    requiredAuthority: 'Supervisor',
    submittedByUserId: 'u-other',
    postingStatus: 'NotApplicable',
  });

  // Spec s.11.3: one card per component with Current Balance and Pending (amber when pending).
  it('shows a card for each of the four components', async () => {
    const { element } = await render([]);

    const cards = element.querySelectorAll('.card');
    expect(cards).toHaveLength(4);
    expect(cards[0].querySelector('.pending')?.classList).toContain('has-pending');
    expect(cards[1].querySelector('.pending')?.classList).not.toContain('has-pending');
  });

  // Spec s.11.3: green for an increase, red for a decrease.
  it('colours increases and decreases', async () => {
    const { element } = await render([
      reserveTransaction({ id: 'up', amount: 100 }),
      reserveTransaction({ id: 'down', amount: -100, transactionType: 'Adjust' }),
    ]);

    const amounts = element.querySelectorAll('td.amount');
    expect(amounts[0].classList).toContain('increase');
    expect(amounts[1].classList).toContain('decrease');
  });

  // Spec s.11.3: Approve / Reject only for Supervisor or Manager.
  it('hides Approve and Reject from a Handler', async () => {
    const { element } = await render([pendingByOther], 'Handler');

    expect(button(element, ReserveLabels.approve)).toBeUndefined();
    expect(button(element, ReserveLabels.reject)).toBeUndefined();
  });

  it('lets a Supervisor approve a pending row in their tier', async () => {
    const { element, fixture, state } = await render([pendingByOther], 'Supervisor');

    button(element, ReserveLabels.approve)!.click();
    await fixture.whenStable();

    expect(approved).toEqual(['t-pending']);
    expect(notices).toContainEqual({ severity: 'success', message: ReserveLabels.approved });
    expect(state.reload).toHaveBeenCalled();
  });

  it('disables Approve on a row that needs a Manager for a Supervisor', async () => {
    const { element } = await render(
      [{ ...pendingByOther, requiredAuthority: 'Manager' }],
      'Supervisor',
    );

    expect(button(element, ReserveLabels.approve)!.disabled).toBe(true);
  });

  it('disables Approve on the approver own submission (no self-approval)', async () => {
    const { element } = await render([{ ...pendingByOther, submittedByUserId: Me }], 'Manager');

    expect(button(element, ReserveLabels.approve)!.disabled).toBe(true);
    expect(button(element, ReserveLabels.retract)).toBeDefined();
  });

  // Spec s.11.3: Retract only for the submitter.
  it('shows Retract only to the submitter', async () => {
    const { element } = await render([pendingByOther], 'Handler');

    expect(button(element, ReserveLabels.retract)).toBeUndefined();
  });

  it('shows Retry on a failed GL posting', async () => {
    const { element } = await render([reserveTransaction({ postingStatus: 'Failed' })]);

    expect(button(element, ReserveLabels.retry)).toBeDefined();
  });

  it('disables Add reserve without a linked policy', async () => {
    const { element } = await render([], 'Handler', { policyId: null });

    expect(button(element, ReserveLabels.addReserve)!.disabled).toBe(true);
  });

  it('disables Add reserve on a locked claim', async () => {
    const { element } = await render([], 'Handler', { locked: true });

    expect(button(element, ReserveLabels.addReserve)!.disabled).toBe(true);
  });

  it('opens the panel and reports a submission that needs approval with its warnings', async () => {
    panelResult = {
      transaction: reserveTransaction({ approvalStatus: 'PendingApproval' }),
      warnings: ['Claim total above limit'],
    };
    const { element, fixture, state } = await render([], 'Manager');

    button(element, ReserveLabels.addReserve)!.click();
    await fixture.whenStable();

    expect(panels[0].canSetOverride).toBe(true);
    expect(panels[0].components).toHaveLength(1);
    expect(panels[0].approvedTotal).toBe(30_000);
    expect(notices).toEqual([
      { severity: 'success', message: ReserveLabels.submittedForApproval },
      { severity: 'warning', message: 'Claim total above limit' },
    ]);
    expect(state.reload).toHaveBeenCalled();
  });
});
