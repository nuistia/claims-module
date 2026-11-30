import { Routes } from '@angular/router';
import { AppPaths } from './core/constants/app-paths';

/** Each feature is lazy-loaded with its own route file (spec 11.4). */
export const routes: Routes = [
  { path: '', pathMatch: 'full', redirectTo: AppPaths.claims },
  {
    path: AppPaths.claims,
    loadChildren: () =>
      import('./features/claims-list/claims-list.routes').then((m) => m.claimsListRoutes),
  },
  {
    // Before the `:id` route, so "new" is not read as a claim id.
    path: `${AppPaths.claims}/${AppPaths.newClaim}`,
    loadChildren: () =>
      import('./features/fnol-intake/fnol-intake.routes').then((m) => m.fnolIntakeRoutes),
  },
  {
    path: `${AppPaths.claims}/:${AppPaths.claimIdParam}`,
    loadChildren: () =>
      import('./features/claim-detail/claim-detail.routes').then((m) => m.claimDetailRoutes),
  },
  { path: '**', redirectTo: AppPaths.claims },
];
