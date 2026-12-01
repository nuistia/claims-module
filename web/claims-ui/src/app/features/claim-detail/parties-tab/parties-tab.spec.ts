import { HttpErrorResponse, HttpStatusCode } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { Observable, of, throwError } from 'rxjs';
import { ClaimsService } from '../../../api/claims.service';
import { ClaimDetail, NewClaimParty } from '../../../api/models';
import { ClaimDetailLabels } from '../../../core/constants/claim-detail';
import { NotificationService } from '../../../core/notifications/notification.service';
import { ConfirmDialogService } from '../../../shared/confirm-dialog/confirm-dialog.service';
import { claimDetail, fakeState, party } from '../testing';
import { PartiesTab } from './parties-tab';

describe('PartiesTab', () => {
  let added: NewClaimParty[];
  let removed: string[];
  let addResult: Observable<{ partyId: string }>;
  let confirmed: boolean;

  async function render(claim: ClaimDetail, locked = false) {
    added = [];
    removed = [];
    const { state, provider } = fakeState(locked);
    TestBed.configureTestingModule({
      providers: [
        provider,
        {
          provide: ClaimsService,
          useValue: {
            addParty: (_: string, body: NewClaimParty) => {
              added.push(body);
              return addResult;
            },
            removeParty: (_: string, partyId: string) => {
              removed.push(partyId);
              return of(undefined);
            },
          },
        },
        {
          provide: ConfirmDialogService,
          useValue: { confirm: () => of(confirmed ? { reason: null } : undefined) },
        },
        { provide: NotificationService, useValue: { success: vi.fn() } },
      ],
    });
    const fixture = TestBed.createComponent(PartiesTab);
    fixture.componentRef.setInput('claim', claim);
    await fixture.whenStable();
    const element = fixture.nativeElement as HTMLElement;
    const button = (text: string, root: ParentNode = element) =>
      [...root.querySelectorAll('button')].find((b) => b.textContent?.trim().endsWith(text))!;
    return { fixture, element, state, button };
  }

  beforeEach(() => {
    addResult = of({ partyId: 'new' });
    confirmed = true;
  });

  it('lists every party with role, name, contact and status', async () => {
    const { element } = await render(
      claimDetail({ parties: [party('ann', 'Claimant'), party('bob', 'Witness', false)] }),
    );

    const rows = element.querySelectorAll('tr.mat-mdc-row');
    expect(rows).toHaveLength(2);
    expect(rows[0].textContent).toContain('Claimant');
    expect(rows[0].textContent).toContain('ann Lee');
    expect(rows[0].textContent).toContain('ann@example.test');
    expect(rows[1].textContent).toContain(ClaimDetailLabels.inactive);
    // An inactive party has no Remove button.
    expect(rows[1].querySelector('button')).toBeNull();
  });

  it('disables Remove for the last active Claimant (spec s.10.1)', async () => {
    const { element, button } = await render(
      claimDetail({ parties: [party('ann', 'Claimant'), party('bob', 'Witness')] }),
    );
    const rows = element.querySelectorAll('tr.mat-mdc-row');

    expect(button(ClaimDetailLabels.remove, rows[0]).disabled).toBe(true);
    expect(button(ClaimDetailLabels.remove, rows[1]).disabled).toBe(false);
  });

  it('removes a party after confirmation, then reloads', async () => {
    const { element, button, state } = await render(
      claimDetail({ parties: [party('ann', 'Claimant'), party('bob', 'Witness')] }),
    );

    button(ClaimDetailLabels.remove, element.querySelectorAll('tr.mat-mdc-row')[1]).click();

    expect(removed).toEqual(['bob']);
    expect(state.reload).toHaveBeenCalled();
  });

  it('does nothing when the removal is cancelled', async () => {
    confirmed = false;
    const { element, button, state } = await render(
      claimDetail({ parties: [party('ann', 'Claimant'), party('bob', 'Witness')] }),
    );

    button(ClaimDetailLabels.remove, element.querySelectorAll('tr.mat-mdc-row')[1]).click();

    expect(removed).toEqual([]);
    expect(state.reload).not.toHaveBeenCalled();
  });

  it('adds a party from the inline form, then closes it and reloads', async () => {
    const { fixture, element, button, state } = await render(claimDetail());
    button(ClaimDetailLabels.addParty).click();
    await fixture.whenStable();

    const component = fixture.componentInstance as unknown as {
      draft: { patchValue(value: object): void };
    };
    component.draft.patchValue({ role: 'Witness', firstName: 'Bob', lastName: 'Ray' });
    button(ClaimDetailLabels.save).click();
    await fixture.whenStable();

    expect(added).toEqual([
      {
        role: 'Witness',
        type: 'Person',
        firstName: 'Bob',
        lastName: 'Ray',
        companyName: null,
        email: null,
        phone: null,
      },
    ]);
    expect(state.reload).toHaveBeenCalled();
    expect(element.querySelector('form')).toBeNull();
  });

  it('puts a 422 message under its field and keeps the form open', async () => {
    addResult = throwError(
      () =>
        new HttpErrorResponse({
          status: HttpStatusCode.UnprocessableEntity,
          error: {
            title: 'Validation',
            status: 422,
            errors: { Email: ['The email is not valid.'] },
          },
        }),
    );
    const { fixture, element, button } = await render(claimDetail());
    button(ClaimDetailLabels.addParty).click();
    await fixture.whenStable();
    const component = fixture.componentInstance as unknown as {
      draft: { patchValue(value: object): void };
    };
    component.draft.patchValue({ role: 'Witness', firstName: 'Bob', lastName: 'Ray' });

    button(ClaimDetailLabels.save).click();
    await fixture.whenStable();

    expect(element.querySelector('form')).not.toBeNull();
    expect(element.querySelector('mat-error')?.textContent).toContain('The email is not valid.');
  });

  it('disables Add party and Remove on a locked claim (B14)', async () => {
    const { element, button } = await render(
      claimDetail({ status: 'Closed', parties: [party('ann', 'Claimant'), party('b', 'Witness')] }),
      true,
    );

    expect(button(ClaimDetailLabels.addParty).disabled).toBe(true);
    const rows = element.querySelectorAll('tr.mat-mdc-row');
    expect(button(ClaimDetailLabels.remove, rows[1]).disabled).toBe(true);
  });
});
