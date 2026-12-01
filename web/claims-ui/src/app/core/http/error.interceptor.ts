import { HttpErrorResponse, HttpInterceptorFn, HttpStatusCode } from '@angular/common/http';
import { inject } from '@angular/core';
import { catchError, throwError } from 'rxjs';
import {
  ErrorMessages,
  ErrorMessagesByStatus,
  moreMessagesSuffix,
} from '../constants/error-messages';
import { NotificationService, NotificationSeverity } from '../notifications/notification.service';
import { problemDetailsOf, problemMessages } from './problem-details';

/**
 * Shows every failed API request in a snackbar (spec s.11.4; decisions.md F3), then passes the
 * error on, so a form can still put 422 messages under its fields (see applyServerErrors).
 * `catchError` sees the failure, `throwError` re-raises it for the caller.
 */
export const errorInterceptor: HttpInterceptorFn = (request, next) => {
  const notifications = inject(NotificationService);

  return next(request).pipe(
    catchError((error: unknown) => {
      if (error instanceof HttpErrorResponse) {
        notifications.show(errorMessage(error), errorSeverity(error.status));
      }

      return throwError(() => error);
    }),
  );
};

/** Input and state problems the user can fix are warnings; everything else is an error. */
export function errorSeverity(status: number): NotificationSeverity {
  return status === HttpStatusCode.BadRequest ||
    status === HttpStatusCode.Conflict ||
    status === HttpStatusCode.UnprocessableEntity
    ? 'warning'
    : 'error';
}

/** The API's own message where there is one, otherwise a text for the status. */
export function errorMessage(error: HttpErrorResponse): string {
  if (error.status === 0) {
    return ErrorMessages.network;
  }

  const problem = problemDetailsOf(error);
  const messages = problem ? problemMessages(problem) : [];
  if (messages.length > 0) {
    const [first, ...rest] = messages;
    return rest.length > 0 ? first + moreMessagesSuffix(rest.length) : first;
  }

  if (error.status >= HttpStatusCode.InternalServerError) {
    return ErrorMessages.server;
  }

  return ErrorMessagesByStatus[error.status] ?? problem?.title ?? ErrorMessages.unexpected;
}
