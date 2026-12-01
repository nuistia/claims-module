import {
  AbstractControl,
  FormArray,
  FormControl,
  FormGroup,
  ValidatorFn,
  Validators,
} from '@angular/forms';
import {
  AssetType,
  CauseOfLossCode,
  CreateClaimCommand,
  NewRiskObject,
  Policy,
  ReserveComponentType,
} from '../../api/models';
import { FnolLabels, FnolLimits, InForceStatus } from '../../core/constants/fnol-intake';
import { fieldError as commonFieldError } from '../../shared/forms/field-error';
import {
  PartyForm,
  createPartyForm,
  optionalText,
  toNewParty,
} from '../../shared/party-form/party-form';

// The FNOL form (spec s.11.2): one FormGroup per step, typed, so `form.value` and the controls'
// names are checked by the compiler. The control names match the API's fields in camelCase
// (`lossDate`, `parties.0.email`, `initialReserve.amount`), so applyServerErrors finds them.

/** The component that may be negative (spec s.6.1); every other initial reserve must be > 0. */
const NegativeAllowedComponent: ReserveComponentType = 'SubrogationRecoverable';

export type RiskObjectForm = FormGroup<{
  assetType: FormControl<AssetType | null>;
  assetDescription: FormControl<string>;
  damageDescription: FormControl<string>;
  assetReference: FormControl<string>;
}>;

export type LossDetailsForm = FormGroup<{
  unknownPolicy: FormControl<boolean>;
  /** Text while the user types, the Policy once one is picked from the list. */
  policy: FormControl<Policy | string | null>;
  /** The day; the time is in `lossTime`. */
  lossDate: FormControl<Date | null>;
  lossTime: FormControl<Date | null>;
  /** Text while the user types, the code once one is picked from the list. */
  causeOfLossCode: FormControl<CauseOfLossCode | string | null>;
  lossDescription: FormControl<string>;
  lossLocation: FormControl<string>;
  estimatedLossAmount: FormControl<number | null>;
}>;

export type PartiesAndRisksForm = FormGroup<{
  parties: FormArray<PartyForm>;
  riskObjects: FormArray<RiskObjectForm>;
  /** The inline Add Party row. Disabled (and so ignored by the step's validity) while closed. */
  partyDraft: PartyForm;
  /** The inline Add Risk Object row, disabled while closed. */
  riskObjectDraft: RiskObjectForm;
}>;

export type ReserveForm = FormGroup<{
  initialReserve: FormGroup<{
    component: FormControl<ReserveComponentType | null>;
    amount: FormControl<number | null>;
  }>;
}>;

// ----- Validators -----

/** The value must be an object picked from an autocomplete list, not typed text. */
export const pickedFromList: ValidatorFn = (control) =>
  control.value !== null && typeof control.value === 'object' ? null : { notPicked: true };

/**
 * The loss date and time as one Date: the day from the date picker, the hours and minutes from the
 * time picker. They are two controls, because one control bound to both pickers doesn't update
 * the other input. Null until both are set.
 */
export function lossDateTime(date: Date | null, time: Date | null): Date | null {
  if (!date || !time || Number.isNaN(date.getTime()) || Number.isNaN(time.getTime())) {
    return null;
  }

  const combined = new Date(date);
  combined.setHours(time.getHours(), time.getMinutes(), 0, 0);
  return combined;
}

/**
 * BR-C-01: the loss date and time can't be in the future. It sits on the date control and reads
 * the sibling time, so the form re-runs it when the time changes.
 */
export function notInFuture(now: () => Date = () => new Date()): ValidatorFn {
  return (control) => {
    const time = (control.parent?.get('lossTime')?.value as Date | null) ?? null;
    const value = lossDateTime(control.value as Date | null, time);
    return value && value.getTime() > now().getTime() ? { inFuture: true } : null;
  };
}

/** BR-C-07: at least `length` characters once surrounding spaces are removed. */
export function minTrimmedLength(length: number): ValidatorFn {
  return (control) => {
    const value = (control.value as string | null) ?? '';
    return value.trim().length >= length ? null : { minTrimmedLength: { required: length } };
  };
}

/**
 * The optional initial reserve's amount (spec s.11.2 step 3, BR-R-01): no component means no
 * reserve; with a component the amount is required, not zero, and positive except for
 * SubrogationRecoverable. It reads the sibling component, so the form re-runs it when the
 * component changes.
 */
export const initialReserveAmount: ValidatorFn = (control) => {
  const component = control.parent?.get('component')?.value as ReserveComponentType | null;
  const amount = control.value as number | null;
  if (component === null || component === undefined) {
    return null;
  }

  if (amount === null || !Number.isFinite(amount)) {
    return { required: true };
  }

  if (amount === 0) {
    return { zero: true };
  }

  return amount < 0 && component !== NegativeAllowedComponent ? { notPositive: true } : null;
};

/** The step can't be left with an inline row still open: its data would be lost. */
export const noOpenDraft: ValidatorFn = (group) =>
  group.get('partyDraft')?.enabled || group.get('riskObjectDraft')?.enabled
    ? { draftOpen: true }
    : null;

/** The texts of the FNOL form's own validators; the common ones come from FieldErrorMessages. */
const FnolFieldErrorTexts: Readonly<Record<string, string>> = {
  inFuture: FnolLabels.lossDateInFuture,
  minTrimmedLength: FnolLabels.lossDescriptionTooShort,
  zero: FnolLabels.reserveAmountNotZero,
  notPositive: FnolLabels.reserveAmountPositive,
};

/** The one message a `mat-error` of the FNOL form shows for a control (see shared fieldError). */
export function fieldError(
  control: AbstractControl,
  overrides: Readonly<Record<string, string>> = {},
): string {
  return commonFieldError(control, { ...FnolFieldErrorTexts, ...overrides });
}

// ----- Factories -----

export function createRiskObjectForm(): RiskObjectForm {
  return new FormGroup({
    assetType: new FormControl<AssetType | null>(null, Validators.required),
    assetDescription: new FormControl('', {
      nonNullable: true,
      validators: [Validators.required, Validators.maxLength(FnolLimits.assetDescriptionMaxLength)],
    }),
    damageDescription: new FormControl('', { nonNullable: true }),
    assetReference: new FormControl('', {
      nonNullable: true,
      validators: Validators.maxLength(FnolLimits.assetReferenceMaxLength),
    }),
  });
}

export function createLossDetailsForm(now?: () => Date): LossDetailsForm {
  return new FormGroup({
    unknownPolicy: new FormControl(false, { nonNullable: true }),
    policy: new FormControl<Policy | string | null>(null, pickedFromList),
    lossDate: new FormControl<Date | null>(null, [Validators.required, notInFuture(now)]),
    lossTime: new FormControl<Date | null>(null, Validators.required),
    causeOfLossCode: new FormControl<CauseOfLossCode | string | null>(null, pickedFromList),
    lossDescription: new FormControl('', {
      nonNullable: true,
      validators: minTrimmedLength(FnolLimits.lossDescriptionMinLength),
    }),
    lossLocation: new FormControl('', {
      nonNullable: true,
      validators: Validators.maxLength(FnolLimits.lossLocationMaxLength),
    }),
    estimatedLossAmount: new FormControl<number | null>(null, Validators.min(0)),
  });
}

export function createPartiesAndRisksForm(): PartiesAndRisksForm {
  const form = new FormGroup(
    {
      parties: new FormArray<PartyForm>([]),
      riskObjects: new FormArray<RiskObjectForm>([]),
      partyDraft: createPartyForm(),
      riskObjectDraft: createRiskObjectForm(),
    },
    { validators: noOpenDraft },
  );
  form.controls.partyDraft.disable();
  form.controls.riskObjectDraft.disable();
  return form;
}

export function createReserveForm(): ReserveForm {
  return new FormGroup({
    initialReserve: new FormGroup({
      component: new FormControl<ReserveComponentType | null>(null),
      amount: new FormControl<number | null>(null, initialReserveAmount),
    }),
  });
}

/** A copy of a saved draft row for the step's list, so the row can be reset for the next one. */
export function copyRiskObjectForm(draft: RiskObjectForm): RiskObjectForm {
  const copy = createRiskObjectForm();
  copy.setValue(draft.getRawValue());
  return copy;
}

// ----- Reading the form -----

/** Whether the parties include a Claimant (BR-C-03): the step shows a warning while not. */
export function hasClaimant(parties: FormArray<PartyForm>): boolean {
  return parties.controls.some((party) => party.controls.role.value === 'Claimant');
}

/**
 * The in-force badge (spec s.11.2 step 1): green when the loss date falls within the policy's
 * effective period, amber when the policy is not active or the date is outside it. The period is
 * compared by UTC day, like the API's Policy.Covers, so the badge and the saved warning agree.
 * Null until a loss date is entered, unless the policy is not active anyway.
 */
export function inForceStatus(policy: Policy, lossDate: Date | null): InForceStatus | null {
  // The day decides, so a date without a time is enough.
  if (policy.status !== 'Active') {
    return 'notInForce';
  }

  if (!lossDate || Number.isNaN(lossDate.getTime())) {
    return null;
  }

  const lossDay = lossDate.toISOString().slice(0, 'yyyy-mm-dd'.length);
  return lossDay >= policy.effectiveDate && lossDay <= policy.expirationDate
    ? 'inForce'
    : 'outsidePeriod';
}

function toNewRiskObject(riskObject: RiskObjectForm): NewRiskObject {
  const value = riskObject.getRawValue();
  return {
    assetType: value.assetType!,
    assetDescription: value.assetDescription.trim(),
    damageDescription: optionalText(value.damageDescription),
    assetReference: optionalText(value.assetReference),
    // The screen spec has no primary flag (spec s.11.2), so none is marked.
    isPrimary: false,
  };
}

/**
 * The `POST /api/claims` body from the three steps (spec s.5.2: everything in one request). With
 * Unknown Policy on, the policy and the reserve section are disabled, so neither is sent.
 */
export function toCreateClaimCommand(
  lossDetails: LossDetailsForm,
  partiesAndRisks: PartiesAndRisksForm,
  reserve: ReserveForm,
): CreateClaimCommand {
  const details = lossDetails.getRawValue();
  const policy = details.unknownPolicy ? null : (details.policy as Policy | null);
  const cause = details.causeOfLossCode as CauseOfLossCode | null;
  const initialReserve = reserve.controls.initialReserve;
  const { component, amount } = initialReserve.getRawValue();

  return {
    policyId: policy?.id ?? null,
    lossDate: lossDateTime(details.lossDate, details.lossTime)!.toISOString(),
    lossDescription: details.lossDescription.trim(),
    causeOfLossCode: cause?.code ?? '',
    lossLocation: optionalText(details.lossLocation),
    estimatedLossAmount: details.estimatedLossAmount,
    parties: partiesAndRisks.controls.parties.controls.map(toNewParty),
    riskObjects: partiesAndRisks.controls.riskObjects.controls.map(toNewRiskObject),
    initialReserve:
      initialReserve.enabled && component !== null && amount !== null
        ? { component, amount }
        : null,
  };
}
