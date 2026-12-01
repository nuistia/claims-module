import { inject } from '@angular/core';
import {
  Observable,
  catchError,
  debounceTime,
  distinctUntilChanged,
  filter,
  map,
  of,
  startWith,
  switchMap,
} from 'rxjs';
import { Policy } from '../../api/models';
import { PoliciesService } from '../../api/policies.service';
import { PolicySearchDebounceMs } from '../../core/constants/fnol-intake';

/**
 * The policy typeahead (spec s.11.2), for an autocomplete whose control holds the typed text or
 * the picked Policy. Each typed term, once the user pauses, searches the API; switchMap drops the
 * answer of an older search, so the list always matches the latest text. A picked Policy is not
 * searched. An empty field lists the first policies (the API's default list, ordered by number), and
 * the list is loaded before the first keystroke, so clicking the field opens it at once. Call it
 * in an injection context (a field initialiser), because it injects the service.
 */
export function policySearch(values: Observable<Policy | string | null>): Observable<Policy[]> {
  const policies = inject(PoliciesService);
  return values.pipe(
    startWith(''),
    filter((value): value is string => typeof value === 'string'),
    map((term) => term.trim()),
    debounceTime(PolicySearchDebounceMs),
    distinctUntilChanged(),
    switchMap((term) => policies.search(term).pipe(catchError(() => of([])))),
  );
}

/** "POL-2024-001001 · Meridian Transport LLC" for a picked policy, the typed text otherwise. */
export function displayPolicy(value: Policy | string | null): string {
  return value && typeof value === 'object'
    ? `${value.policyNumber} · ${value.clientName}`
    : (value ?? '');
}
