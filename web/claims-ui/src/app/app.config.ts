import { provideHttpClient, withInterceptors } from '@angular/common/http';
import {
  ApplicationConfig,
  inject,
  provideAppInitializer,
  provideBrowserGlobalErrorListeners,
} from '@angular/core';
import { provideRouter } from '@angular/router';
import { routes } from './app.routes';
import { AppConfigService } from './core/config/app-config.service';
import { authInterceptor } from './core/http/auth.interceptor';
import { correlationIdInterceptor } from './core/http/correlation-id.interceptor';
import { errorInterceptor } from './core/http/error.interceptor';

export const appConfig: ApplicationConfig = {
  providers: [
    provideBrowserGlobalErrorListeners(),
    provideRouter(routes),
    // Interceptors run in this order on the way out and in reverse on the way back, so the error
    // interceptor sees every failure, including a failed sign-in.
    provideHttpClient(
      withInterceptors([errorInterceptor, correlationIdInterceptor, authInterceptor]),
    ),
    // Read config.json before anything calls the API (decisions.md F10).
    provideAppInitializer(() => inject(AppConfigService).load()),
  ],
};
