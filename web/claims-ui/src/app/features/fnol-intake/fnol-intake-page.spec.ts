import { HttpErrorResponse } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { Observable, of, throwError } from 'rxjs';
import { ClaimsService } from '../../api/claims.service';
import { ClaimDetail, CreateClaimCommand, IntakeIssue } from '../../api/models';
import { PoliciesService } from '../../api/policies.service';
import { ReferenceDataService } from '../../api/reference-data.service';
import { FnolSteps, claimCreatedMessage } from '../../core/constants/fnol-intake';
import { NotificationService } from '../../core/notifications/notification.service';
import { ConfirmDialogService } from '../../shared/confirm-dialog/confirm-dialog.service';
import { ServerErrorKey } from '../../shared/forms/server-errors';
import { FnolIntakePage } from './fnol-intake-page';
import { FnolIntakeState } from './fnol-intake-state';

const Warning: IntakeIssue = {
  code: 'NO_RISK_OBJECTS',
  severity: 'Warning',
  message: 'No risk objects linked to the claim.',
};

describe('FnolIntakePage', () => {
  let issues: IntakeIssue[];
  let confirmed: boolean;
  let createResult: Observable<ClaimDetail>;
  let created: { command: CreateClaimCommand; key: string }[];
  let dialogs: string[][];
  let successes: string[];

  async function render() {
    created = [];
    dialogs = [];
    successes = [];
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        {
          provide: ClaimsService,
          useValue: {
            checkIntake: () => of(issues),
            create: (command: CreateClaimCommand, key: string) => {
              created.push({ command, key });
              return createResult;
            },
          },
        },
        { provide: PoliciesService, useValue: { search: () => of([]) } },
        {
          provide: ReferenceDataService,
          useValue: { causeOfLossCodes: () => of([]), reserveAuthority: () => of(null) },
        },
        {
          provide: ConfirmDialogService,
          useValue: {
            confirm: (data: { details: string[] }) => {
              dialogs.push(data.details);
              return of(confirmed ? { reason: null } : undefined);
            },
          },
        },
        {
          provide: NotificationService,
          useValue: { success: (message: string) => successes.push(message) },
        },
      ],
    });
    const fixture = TestBed.createComponent(FnolIntakePage);
    await fixture.whenStable();
    const state = fixture.debugElement.injector.get(FnolIntakeState);
    return { fixture, state, page: fixture.componentInstance as unknown as { create(): void } };
  }

  /** A valid step 1 with Unknown Policy on; steps 2 and 3 are valid when empty. */
  function fillStepOne(state: FnolIntakeState): void {
    state.lossDetails.patchValue({
      unknownPolicy: true,
      lossDate: new Date(2025, 5, 15),
      lossTime: new Date(2025, 5, 15, 10, 30),
      causeOfLossCode: {
        code: 'COL-FIRE',
        name: 'Fire',
        perilCategory: 'Property',
        description: null,
      },
      lossDescription: 'Kitchen fire spread to the living room.',
    });
  }

  beforeEach(() => {
    issues = [];
    confirmed = true;
    createResult = of({ id: 'c1', claimNumber: 'CLM-2026-0000001' } as ClaimDetail);
  });

  it('keeps Create Claim disabled until the steps are valid (spec s.11.2)', async () => {
    const { fixture, state } = await render();
    const button = () =>
      [...(fixture.nativeElement as HTMLElement).querySelectorAll('button')].find((b) =>
        b.textContent?.includes('Create Claim'),
      )!;

    expect(button().disabled).toBe(true);

    fillStepOne(state);
    await fixture.whenStable();
    expect(button().disabled).toBe(false);
  });

  it('creates with the form key and opens the claim with its number (spec s.11.2)', async () => {
    const { state, page } = await render();
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    fillStepOne(state);

    page.create();

    expect(dialogs).toEqual([]);
    expect(created).toHaveLength(1);
    expect(created[0].key).toBe(state.idempotencyKey);
    expect(created[0].command.policyId).toBeNull();
    expect(successes).toEqual([claimCreatedMessage('CLM-2026-0000001')]);
    expect(navigate).toHaveBeenCalledWith(['/', 'claims', 'c1']);
  });

  it('asks first when the claim would get issues, and creates on confirm', async () => {
    issues = [Warning];
    const { state, page } = await render();
    vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    fillStepOne(state);

    page.create();

    expect(dialogs).toEqual([['Warning: No risk objects linked to the claim.']]);
    expect(created).toHaveLength(1);
  });

  it('creates nothing when the warnings dialog is cancelled', async () => {
    issues = [Warning];
    confirmed = false;
    const { state, page } = await render();
    fillStepOne(state);

    page.create();

    expect(created).toHaveLength(0);
  });

  it('puts a 422 on the fields and opens the step that has them', async () => {
    createResult = throwError(
      () =>
        new HttpErrorResponse({
          status: 422,
          error: {
            type: 'validation',
            title: 'Invalid',
            status: 422,
            errors: { LossDescription: ['Loss description is required.'] },
          },
        }),
    );
    const { fixture, state, page } = await render();
    fillStepOne(state);

    page.create();
    await fixture.whenStable();

    expect(state.lossDetails.controls.lossDescription.getError(ServerErrorKey)).toBe(
      'Loss description is required.',
    );
    expect(state.stepMessages()[FnolSteps.lossDetails]).toEqual(['Loss description is required.']);
  });
});
