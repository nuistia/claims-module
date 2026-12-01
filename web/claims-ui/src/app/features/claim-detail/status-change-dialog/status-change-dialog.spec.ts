import { TestBed } from '@angular/core/testing';
import { MAT_DIALOG_DATA, MatDialogRef } from '@angular/material/dialog';
import { ClaimDetail, ClaimReserves, ReserveComponentSummary } from '../../../api/models';
import { ClaimDetailLabels } from '../../../core/constants/claim-detail';
import { closingChecks } from '../claim-detail-rules';
import { StatusChangeDialog, StatusChangeDialogData } from './status-change-dialog';

const Claimant = { partyRole: 'Claimant', isActive: true };

function checks(balance: number, withClaimant = true) {
  const claim = { parties: withClaimant ? [Claimant] : [], validationIssues: [] };
  const reserves = {
    components: [{ currentAmount: balance } as ReserveComponentSummary],
    transactions: [],
  } as unknown as ClaimReserves;
  return closingChecks(claim as unknown as ClaimDetail, reserves);
}

describe('StatusChangeDialog', () => {
  const close = vi.fn();

  async function render(data: StatusChangeDialogData) {
    close.mockClear();
    TestBed.configureTestingModule({
      providers: [
        { provide: MAT_DIALOG_DATA, useValue: data },
        { provide: MatDialogRef, useValue: { close } },
      ],
    });
    const fixture = TestBed.createComponent(StatusChangeDialog);
    await fixture.whenStable();
    const element = fixture.nativeElement as HTMLElement;
    const confirmButton = () =>
      [...element.querySelectorAll('button')].find((b) =>
        b.textContent?.includes(ClaimDetailLabels.statusConfirm),
      )!;
    const type = async (selector: string, value: string) => {
      const field = element.querySelector<HTMLTextAreaElement>(selector)!;
      field.value = value;
      field.dispatchEvent(new Event('input'));
      await fixture.whenStable();
    };
    return { fixture, element, confirmButton, type };
  }

  const base = { claimNumber: 'CLM-2025-0000001', from: 'Open' } as const;

  it('confirms a move without conditions straight away', async () => {
    const { confirmButton } = await render({ ...base, target: 'UnderInvestigation', checks: null });

    confirmButton().click();

    expect(close).toHaveBeenCalledWith({ reason: null, confirmOpenReserves: false });
  });

  it('waits for the withdrawal reason, then returns it trimmed', async () => {
    const { confirmButton, type } = await render({ ...base, target: 'Withdrawn', checks: null });
    expect(confirmButton().disabled).toBe(true);

    await type('textarea', '  Duplicate claim  ');
    confirmButton().click();

    expect(close).toHaveBeenCalledWith({ reason: 'Duplicate claim', confirmOpenReserves: false });
  });

  it('shows the closing checklist and blocks while a condition fails', async () => {
    const { element, confirmButton } = await render({
      ...base,
      target: 'Closed',
      checks: checks(0, false),
    });

    expect(element.querySelectorAll('.checklist li')).toHaveLength(4);
    expect(element.querySelector('.blocked')?.textContent).toContain(
      ClaimDetailLabels.closingBlocked,
    );
    expect(confirmButton().disabled).toBe(true);
  });

  it('needs the confirmation and a justification to close with open reserves (CC-04)', async () => {
    const { element, confirmButton, type, fixture } = await render({
      ...base,
      target: 'Closed',
      checks: checks(100),
    });
    expect(confirmButton().disabled).toBe(true);

    await type('textarea', 'Final payment pending');
    expect(confirmButton().disabled).toBe(true);

    element.querySelector<HTMLInputElement>('mat-checkbox input')!.click();
    await fixture.whenStable();
    confirmButton().click();

    expect(close).toHaveBeenCalledWith({
      reason: 'Final payment pending',
      confirmOpenReserves: true,
    });
  });
});
