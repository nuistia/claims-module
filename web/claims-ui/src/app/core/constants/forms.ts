/**
 * The message under a field (`mat-error`) for each common validator key. A form can add or
 * override keys of its own (see shared/forms/field-error.ts).
 */
export const FieldErrorMessages: Readonly<Record<string, string>> = {
  required: 'Required.',
  email: 'Enter a valid email address.',
  maxlength: 'This is too long.',
  min: 'The amount cannot be negative.',
  matDatepickerParse: 'Enter a valid date.',
  matTimepickerParse: 'Enter a valid time.',
};

/** "12 / 4000" under a field with a length limit. */
export function lengthCounterLabel(count: number, maxLength: number): string {
  return `${count} / ${maxLength}`;
}

/** The diameter of the spinner inside a busy button, in pixels (MatSpinner's input). */
export const ButtonSpinnerDiameter = 18;
