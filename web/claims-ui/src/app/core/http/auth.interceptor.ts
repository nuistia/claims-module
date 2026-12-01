import { HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { switchMap } from 'rxjs';
import { ApiPaths } from '../constants/api-paths';
import { HttpHeaders } from '../constants/http-headers';
import { AuthService } from '../auth/auth.service';

/**
 * Adds `Authorization: Bearer <token>` to every API request (spec s.11.4). The token request itself
 * goes out without one, or it would wait for itself. `switchMap` waits for a valid token (signing in
 * when needed) and then sends the request with it.
 */
export const authInterceptor: HttpInterceptorFn = (request, next) => {
  if (request.url.endsWith(ApiPaths.authToken)) {
    return next(request);
  }

  return inject(AuthService)
    .validToken()
    .pipe(
      switchMap((token) =>
        next(
          request.clone({
            setHeaders: { [HttpHeaders.authorization]: `${HttpHeaders.bearerPrefix}${token}` },
          }),
        ),
      ),
    );
};
