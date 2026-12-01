import { Location } from '@angular/common';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { of } from 'rxjs';
import { ClaimsService } from './api/claims.service';
import { ReferenceDataService } from './api/reference-data.service';
import { routes } from './app.routes';
import { ClaimDetailPage } from './features/claim-detail/claim-detail-page';
import { ClaimsListPage } from './features/claims-list/claims-list-page';
import { FnolIntakePage } from './features/fnol-intake/fnol-intake-page';

describe('app routes', () => {
  let harness: RouterTestingHarness;

  beforeEach(async () => {
    // The dashboard loads claims and cause of loss codes, the detail page loads a claim; these
    // tests only check routing.
    TestBed.configureTestingModule({
      providers: [
        provideRouter(routes),
        { provide: ClaimsService, useValue: { list: () => of(null), get: () => of(null) } },
        { provide: ReferenceDataService, useValue: { causeOfLossCodes: () => of([]) } },
      ],
    });
    harness = await RouterTestingHarness.create();
  });

  it('redirects the root to the claims list', async () => {
    const page = await harness.navigateByUrl('/', ClaimsListPage);
    expect(page).toBeInstanceOf(ClaimsListPage);
    expect(TestBed.inject(Location).path()).toBe('/claims');
  });

  it('loads the FNOL form for /claims/new, not the detail page', async () => {
    const page = await harness.navigateByUrl('/claims/new', FnolIntakePage);
    expect(page).toBeInstanceOf(FnolIntakePage);
  });

  it('loads the detail page for /claims/{id}', async () => {
    const page = await harness.navigateByUrl(
      '/claims/0f8fad5b-d9cb-469f-a165-70867728950e',
      ClaimDetailPage,
    );
    expect(page).toBeInstanceOf(ClaimDetailPage);
  });

  it('redirects an unknown path to the claims list', async () => {
    await harness.navigateByUrl('/no-such-page');
    expect(TestBed.inject(Router).url).toBe('/claims');
  });
});
