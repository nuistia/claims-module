import { HttpStatusCode } from '@angular/common/http';

/** Snackbar texts for API errors whose body has no message of its own. */
export const ErrorMessages = {
  network: 'The server cannot be reached. Check your connection and try again.',
  unauthorized: 'Your session has ended. Please try again.',
  forbidden: 'You are not allowed to do this.',
  notFound: 'The requested record was not found.',
  conflict: 'Someone else changed this record. Reload it and try again.',
  server: 'Something went wrong on the server. Please try again.',
  unexpected: 'The request failed.',
} as const;

/** Fallback text per HTTP status. */
export const ErrorMessagesByStatus: Partial<Record<number, string>> = {
  [HttpStatusCode.Unauthorized]: ErrorMessages.unauthorized,
  [HttpStatusCode.Forbidden]: ErrorMessages.forbidden,
  [HttpStatusCode.NotFound]: ErrorMessages.notFound,
  [HttpStatusCode.Conflict]: ErrorMessages.conflict,
};

/** "First message (+2 more)" when a 422 lists several problems. */
export function moreMessagesSuffix(count: number): string {
  return ` (+${count} more)`;
}
