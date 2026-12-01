import { DestroyRef, Injectable, inject, signal } from '@angular/core';
import { takeUntilDestroyed, toSignal } from '@angular/core/rxjs-interop';
import { AbstractControl, FormGroup } from '@angular/forms';
import { Signal } from '@angular/core';
import { map, merge } from 'rxjs';
import { CreateClaimCommand, ProblemDetails } from '../../api/models';
import { FnolSteps } from '../../core/constants/fnol-intake';
import { applyServerErrors } from '../../shared/forms/server-errors';
import {
  createLossDetailsForm,
  createPartiesAndRisksForm,
  createReserveForm,
  toCreateClaimCommand,
} from './fnol-intake-form';

/** API fields the form names differently (decisions.md F19). */
const FieldMap: Readonly<Record<string, string>> = {
  PolicyId: 'policy',
};

/** No messages at the top of any step. */
const NoStepMessages: readonly string[][] = [[], [], []];

/**
 * The FNOL form's state, shared by the page and its three steps (provided by the page, so each
 * visit to /claims/new starts empty). One FormGroup per step (spec s.11.2), plus the messages
 * shown at the top of each step and the form's Idempotency-Key.
 */
@Injectable()
export class FnolIntakeState {
  readonly lossDetails = createLossDetailsForm();
  readonly partiesAndRisks = createPartiesAndRisksForm();
  readonly reserve = createReserveForm();

  /**
   * One key for the whole form (decisions.md F9): a double click or a retry after a network error
   * returns the first claim instead of creating a second one.
   */
  readonly idempotencyKey = crypto.randomUUID();

  /** API messages for the top of each step (spec s.11.2: "inline and at the top of the step"). */
  readonly stepMessages = signal<readonly string[][]>(NoStepMessages);

  private readonly _steps: readonly AbstractControl[] = [
    this.lossDetails,
    this.partiesAndRisks,
    this.reserve,
  ];

  // The forms as signals, for the views that show another step's data (the review summary, the
  // reserve section's Unknown Policy state, the Create Claim button). A component only redraws
  // when something it reads changes; a signal tells it that a form in another step changed.
  readonly lossDetailsValue = formValue(this.lossDetails);
  readonly partiesAndRisksValue = formValue(this.partiesAndRisks);
  readonly reserveValue = formValue(this.reserve);

  /** Create Claim is allowed once every step is valid (spec s.11.2). A disabled step counts as valid. */
  readonly canCreate = toSignal(
    merge(...this._steps.map((step) => step.events)).pipe(map(() => this.allStepsValid())),
    { initialValue: false },
  );

  constructor() {
    const destroyRef = inject(DestroyRef);

    // The future-date check on the date reads the time, so it runs again when the time changes.
    this.lossDetails.controls.lossTime.valueChanges
      .pipe(takeUntilDestroyed(destroyRef))
      .subscribe(() => this.lossDetails.controls.lossDate.updateValueAndValidity());

    // Unknown Policy (spec s.11.2): no policy to pick, and no reserve without a policy (BR-C-06;
    // ARCHITECTURE 10, item 4). A disabled control is left out of the step's validity.
    this.lossDetails.controls.unknownPolicy.valueChanges
      .pipe(takeUntilDestroyed(destroyRef))
      .subscribe((unknown) => {
        const policy = this.lossDetails.controls.policy;
        const reserve = this.reserve.controls.initialReserve;
        if (unknown) {
          policy.disable();
          reserve.reset();
          reserve.disable();
        } else {
          policy.enable();
          reserve.enable();
        }
      });
  }

  private allStepsValid(): boolean {
    return this._steps.every((step) => !step.invalid);
  }

  command(): CreateClaimCommand {
    return toCreateClaimCommand(this.lossDetails, this.partiesAndRisks, this.reserve);
  }

  clearStepMessages(): void {
    this.stepMessages.set(NoStepMessages);
  }

  /**
   * Puts a 422's messages under the matching fields of whichever step has them, and at the top of
   * that step. A message with no field (a business rule) goes to the top of the last step, next to
   * Create Claim.
   *
   * @returns The first step with a message, to show it.
   */
  showServerErrors(problem: ProblemDetails): number {
    const messages: string[][] = this._steps.map(() => []);

    for (const [field, fieldMessages] of Object.entries(problem.errors ?? {})) {
      const single: ProblemDetails = { ...problem, errors: { [field]: fieldMessages } };
      const step = this._steps.findIndex(
        (form) => applyServerErrors(form, single, FieldMap).length === 0,
      );
      messages[step < 0 ? FnolSteps.reserveAndReview : step].push(...fieldMessages);
    }

    this.stepMessages.set(messages);
    const first = messages.findIndex((stepMessages) => stepMessages.length > 0);
    return first < 0 ? FnolSteps.reserveAndReview : first;
  }
}

/** A form's whole value (disabled controls included) as a signal, updated on every form event. */
function formValue<TForm extends FormGroup>(form: TForm): Signal<ReturnType<TForm['getRawValue']>> {
  const read = () => form.getRawValue() as ReturnType<TForm['getRawValue']>;
  return toSignal(form.events.pipe(map(read)), { initialValue: read() });
}
