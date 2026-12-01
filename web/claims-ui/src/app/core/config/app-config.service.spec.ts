import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { AppConfigService } from './app-config.service';

describe('AppConfigService', () => {
  let service: AppConfigService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    service = TestBed.inject(AppConfigService);
    http = TestBed.inject(HttpTestingController);
  });

  it('uses same-origin URLs before config.json is loaded', () => {
    expect(service.apiUrl('api/claims')).toBe('/api/claims');
  });

  it('prefixes API paths with the base URL from config.json (decisions.md F10)', async () => {
    const loading = service.load();
    http.expectOne('config.json').flush({ apiBaseUrl: 'https://api.example.test/' });
    await loading;

    expect(service.apiUrl('api/claims')).toBe('https://api.example.test/api/claims');
  });

  it('keeps the same-origin default when config.json is missing', async () => {
    const loading = service.load();
    http.expectOne('config.json').flush(null, { status: 404, statusText: 'Not Found' });
    await loading;

    expect(service.apiUrl('api/claims')).toBe('/api/claims');
  });
});
