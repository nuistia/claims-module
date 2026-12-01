import { AbstractControl, FormGroup } from '@angular/forms';
import { FieldErrorMessages } from '../../core/constants/forms';
import { ServerErrorKey } from './server-errors';

/**
 * The one message a `mat-error` shows for a control: the API's message first (decisions.md F19),
 * otherwise the text of its first failing validator, from `texts` or the common ones.
 */
export function fieldError(
  control: AbstractControl,
  texts: Readonly<Record<string, string>> = {},
): string {
  const errors = control.errors ?? {};
  if (errors[ServerErrorKey]) {
    return errors[ServerErrorKey] as string;
  }

  const key = Object.keys(errors)[0];
  return key ? (texts[key] ?? FieldErrorMessages[key] ?? '') : '';
}

/** The API's messages on any control of a group, for a card or a row that shows them together. */
export function serverErrorMessages(group: FormGroup): string[] {
  return Object.values(group.controls)
    .map((control) => control.getError(ServerErrorKey) as string | null)
    .filter((message): message is string => !!message);
}
