import { HttpInterceptorFn } from '@angular/common/http';
import { HttpHeaders } from '../constants/http-headers';

/**
 * Gives every request a new `X-Correlation-ID` (a GUID), unless it already has one. The API writes
 * the id into its logs and the audit entries of that request, so a problem seen in the browser can
 * be found on the server.
 */
export const correlationIdInterceptor: HttpInterceptorFn = (request, next) => {
  if (request.headers.has(HttpHeaders.correlationId)) {
    return next(request);
  }

  return next(request.clone({ setHeaders: { [HttpHeaders.correlationId]: crypto.randomUUID() } }));
};
