/**
 * Field limits of the FNOL form. They mirror the API's (LossEvent, ClaimParty, ContactInfo,
 * ClaimRiskObject), so the form stops the user before the API would answer with a 422.
 */
export const FnolLimits = {
  /** BR-C-07: at least 20 characters, surrounding spaces don't count. */
  lossDescriptionMinLength: 20,
  lossLocationMaxLength: 500,
  nameMaxLength: 100,
  companyNameMaxLength: 255,
  emailMaxLength: 255,
  phoneMaxLength: 50,
  assetDescriptionMaxLength: 500,
  assetReferenceMaxLength: 255,
} as const;

/** How long the policy search waits after the last key, in milliseconds. */
export const PolicySearchDebounceMs = 300;

/** The steps of the stepper, in order (spec s.11.2). */
export const FnolSteps = {
  lossDetails: 0,
  partiesAndRisks: 1,
  reserveAndReview: 2,
} as const;

/** The in-force badge next to the selected policy (spec s.11.2 step 1). */
export type InForceStatus = 'inForce' | 'outsidePeriod' | 'notInForce';

export const InForceLabels: Readonly<Record<InForceStatus, string>> = {
  inForce: 'In force',
  outsidePeriod: 'Loss date outside policy period',
  notInForce: 'Policy not in force',
};

/** Texts of the FNOL form. */
export const FnolLabels = {
  title: 'New claim',
  stepLossDetails: 'Policy & loss details',
  stepPartiesAndRisks: 'Parties & risk objects',
  stepReserveAndReview: 'Initial reserve & review',
  next: 'Next',
  back: 'Back',
  cancel: 'Cancel',
  save: 'Save',
  remove: 'Remove',
  policySearch: 'Policy number or client name',
  policyRequired: 'Select a policy from the list, or turn on Unknown Policy.',
  noPolicyMatches: 'No matching policies.',
  unknownPolicy: 'Unknown Policy',
  unknownPolicyNote: 'The claim is created without a policy and gets a "No policy linked" warning.',
  effective: 'Effective',
  coverage: 'Coverage',
  lossDate: 'Loss date',
  lossTime: 'Time',
  lossDateRequired: 'Loss date is required.',
  lossDateInFuture: 'Loss date cannot be in the future.',
  causeOfLoss: 'Cause of loss',
  causeOfLossRequired: 'Select a cause of loss from the list.',
  lossDescription: 'Loss description',
  lossDescriptionTooShort: 'Use at least 20 characters.',
  lossLocation: 'Loss location',
  estimatedLoss: 'Estimated loss amount',
  optional: 'Optional',
  amountNotNegative: 'The amount cannot be negative.',
  tooLong: 'This is too long.',
  parties: 'Parties',
  addParty: 'Add party',
  partyRole: 'Role',
  partyType: 'Type',
  firstName: 'First name',
  lastName: 'Last name',
  companyName: 'Company name',
  email: 'Email',
  phone: 'Phone',
  required: 'Required.',
  invalidEmail: 'Enter a valid email address.',
  noClaimant: 'Add at least one Claimant. A claim without one cannot be opened.',
  riskObjects: 'Risk objects',
  addRiskObject: 'Add risk object',
  assetType: 'Asset type',
  assetDescription: 'Asset description',
  damageDescription: 'Damage description',
  assetReference: 'Reference number (optional)',
  noRiskObjects: 'At least one risk object is recommended.',
  noItems: 'None added yet.',
  initialReserve: 'Initial reserve (optional)',
  reserveComponent: 'Component',
  noReserve: 'No initial reserve',
  reserveAmount: 'Amount',
  reserveAmountRequired: 'Enter an amount, or choose No initial reserve.',
  reserveAmountPositive: 'The amount must be greater than zero.',
  reserveAmountNotZero: 'The amount cannot be zero.',
  reserveNeedsPolicy: 'Link a policy to add a reserve.',
  review: 'Review',
  reviewPolicy: 'Policy',
  reviewNoPolicy: 'Unknown policy',
  createClaim: 'Create Claim',
  warningsTitle: 'Create the claim with these issues?',
  warningsMessage:
    'The claim will be saved as a Draft with these validation issues. You can resolve them later on the claim.',
  warningsConfirm: 'Create anyway',
  invalidDate: 'Enter a valid date.',
  invalidTime: 'Enter a valid time.',
  draftOpen: 'Save or cancel the open row first.',
  reviewParties: 'Parties',
  reviewRiskObjects: 'Risk objects',
  reviewReserve: 'Initial reserve',
} as const;

/** "Claim CLM-2026-0000001 created." */
export function claimCreatedMessage(claimNumber: string): string {
  return `Claim ${claimNumber} created.`;
}

/** "12 / 20 characters minimum" under the loss description. */
export function characterCountLabel(count: number, minimum: number): string {
  return `${count} / ${minimum} characters minimum`;
}

/** The diameter of the spinner inside the Create Claim button, in pixels (MatSpinner's input). */
export const ButtonSpinnerDiameter = 18;
