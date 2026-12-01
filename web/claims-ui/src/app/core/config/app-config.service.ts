import { HttpBackend, HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { AppConfigFile } from '../constants/app-config';

/** The runtime settings in `config.json` (decisions.md F10). */
export interface AppConfig {
  /** The API's address, or empty when the API is on the same origin (the dev server proxies /api). */
  apiBaseUrl: string;
}

const DefaultConfig: AppConfig = { apiBaseUrl: '' };

/**
 * Loads `config.json` once at start-up, so one build serves every environment; the deploy job
 * writes the file. It reads the file with an HttpClient built on HttpBackend, which skips the
 * interceptors: those need the API address that is being loaded here.
 */
@Injectable({ providedIn: 'root' })
export class AppConfigService {
  private readonly _http = new HttpClient(inject(HttpBackend));
  private _config: AppConfig = DefaultConfig;

  async load(): Promise<void> {
    try {
      const loaded = await firstValueFrom(this._http.get<Partial<AppConfig>>(AppConfigFile));
      this._config = { ...DefaultConfig, ...loaded };
    } catch {
      // No file (for example in unit tests): keep the same-origin default.
      this._config = DefaultConfig;
    }
  }

  /** The full URL of an API path such as `api/claims`. */
  apiUrl(path: string): string {
    const base = this._config.apiBaseUrl.replace(/\/+$/, '');
    return base ? `${base}/${path}` : `/${path}`;
  }
}
