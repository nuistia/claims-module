import { HttpErrorResponse } from '@angular/common/http';
import { ProblemDetails } from '../../api/models';

/** The spec s.10.4 error body of a failed request, or null when the body has another shape. */
export function problemDetailsOf(error: unknown): ProblemDetails | null {
  if (!(error instanceof HttpErrorResponse)) {
    return null;
  }

  const body: unknown = error.error;
  if (typeof body !== 'object' || body === null || !('status' in body) || !('title' in body)) {
    return null;
  }

  return body as ProblemDetails;
}

/** Every message of the body's `errors`, in order, without repeats. */
export function problemMessages(problem: ProblemDetails): string[] {
  return [...new Set(Object.values(problem.errors ?? {}).flat())];
}
