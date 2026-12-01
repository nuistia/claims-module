import { TestBed } from '@angular/core/testing';
import { of } from 'rxjs';
import { ClaimsService } from '../../../../api/claims.service';
import { ValidationIssue } from '../../../../api/models';
import { ClaimDetailLabels } from '../../../../core/constants/claim-detail';
import { NotificationService } from '../../../../core/notifications/notification.service';
import { ConfirmDialogService } from '../../../../shared/confirm-dialog/confirm-dialog.service';
import { claimDetail, fakeState } from '../../testing';
import { ValidationIssues } from './validation-issues';

function issue(
  id: string,
  severity: ValidationIssue['severity'],
  status = 'Open',
): ValidationIssue {
  return {
    id,
    code: id,
    severity,
    message: `${id} message`,
    status: status as ValidationIssue['status'],
    raisedAt: '2025-06-15T10:00:00Z',
    acknowledgedAt: null,
    resolvedAt: null,
    waivedAt: null,
    waiveReason: null,
  };
}

describe('ValidationIssues', () => {
  let calls: string[];

  async function render(issues: ValidationIssue[], waiveReason: string | null = 'Verified') {
    calls = [];
    const { state, provider } = fakeState();
    TestBed.configureTestingModule({
      providers: [
        provider,
        {
          provide: ClaimsService,
          useValue: {
            acknowledgeIssue: (_: string, id: string) => {
              calls.push(`ack ${id}`);
              return of(undefined);
            },
            waiveIssue: (_: string, id: string, reason: string) => {
              calls.push(`waive ${id} ${reason}`);
              return of(undefined);
            },
            validate: () => {
              calls.push('validate');
              return of([]);
            },
          },
        },
        {
          provide: ConfirmDialogService,
          useValue: { confirm: () => of(waiveReason ? { reason: waiveReason } : undefined) },
        },
        { provide: NotificationService, useValue: { success: vi.fn() } },
      ],
    });
    const fixture = TestBed.createComponent(ValidationIssues);
    fixture.componentRef.setInput('claim', claimDetail({ validationIssues: issues }));
    await fixture.whenStable();
    const element = fixture.nativeElement as HTMLElement;
    const button = (text: string) =>
      [...element.querySelectorAll('button')].find((b) => b.textContent?.trim() === text)!;
    return { element, state, button };
  }

  it('acknowledges an open Warning (BR-C-02)', async () => {
    const { button, state } = await render([issue('NO_RISK', 'Warning')]);

    button(ClaimDetailLabels.acknowledge).click();

    expect(calls).toEqual(['ack NO_RISK']);
    expect(state.reload).toHaveBeenCalled();
  });

  it('waives an open Critical issue with the reason from the dialog', async () => {
    const { button } = await render([issue('NO_CLAIMANT', 'Critical')]);

    button(ClaimDetailLabels.waive).click();

    expect(calls).toEqual(['waive NO_CLAIMANT Verified']);
  });

  it('does not waive when the dialog is cancelled', async () => {
    const { button, state } = await render([issue('NO_CLAIMANT', 'Critical')], null);

    button(ClaimDetailLabels.waive).click();

    expect(calls).toEqual([]);
    expect(state.reload).not.toHaveBeenCalled();
  });

  it('offers no action on an issue that is no longer open', async () => {
    const { element } = await render([issue('X', 'Warning', 'Acknowledged')]);

    expect(element.querySelectorAll('.issue button')).toHaveLength(0);
  });

  it('runs the checks again', async () => {
    const { button } = await render([]);

    button(ClaimDetailLabels.rerunChecks).click();

    expect(calls).toEqual(['validate']);
  });
});
