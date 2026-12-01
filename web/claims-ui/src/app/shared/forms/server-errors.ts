import { AbstractControl } from '@angular/forms';
import { ProblemDetails } from '../../api/models';

/** The validator key under which a field keeps the API's message; templates read it in a mat-error. */
export const ServerErrorKey = 'server';

/**
 * Puts the messages of a 422 body (spec s.10.4) under the matching form fields (decisions.md F3).
 * The API names fields like its C# properties: `LossDate`, `Parties[0].Email`,
 * `InitialReserve.Amount`. Each becomes a camelCase control path (`lossDate`, `parties.0.email`)
 * unless `fieldMap` names the control for it. Messages with no matching control, such as a
 * business rule error keyed by its code, are returned, so the form can show them at the top.
 *
 * @param form The form, or the step's group, the request was made from.
 * @param problem The error body.
 * @param fieldMap API field name → control path, for fields the form names differently.
 */
export function applyServerErrors(
  form: AbstractControl,
  problem: ProblemDetails,
  fieldMap: Readonly<Record<string, string>> = {},
): string[] {
  const unmatched: string[] = [];

  for (const [field, messages] of Object.entries(problem.errors ?? {})) {
    const control = form.get(fieldMap[field] ?? toControlPath(field));
    if (!control || control === form) {
      unmatched.push(...messages);
      continue;
    }

    control.setErrors({ ...control.errors, [ServerErrorKey]: messages.join(' ') });
    control.markAsTouched();
  }

  return unmatched;
}

/** `Parties[0].Email` → `parties.0.email`. */
export function toControlPath(field: string): string {
  return field
    .replace(/\[(\d+)\]/g, '.$1')
    .split('.')
    .filter((segment) => segment.length > 0)
    .map((segment) => segment.charAt(0).toLowerCase() + segment.slice(1))
    .join('.');
}
