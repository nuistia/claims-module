import { Location } from '@angular/common';
import { Component, computed, inject } from '@angular/core';
import { takeUntilDestroyed, toSignal } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatTabsModule } from '@angular/material/tabs';
import { ActivatedRoute, Router } from '@angular/router';
import { distinctUntilChanged, filter, map } from 'rxjs';
import { AppPaths, NavigationStateKeys } from '../../core/constants/app-paths';
import {
  ClaimDetailLabels,
  ClaimDetailTab,
  ClaimDetailTabLabels,
  ClaimDetailTabParam,
  ClaimDetailTabs,
  DefaultClaimDetailTab,
} from '../../core/constants/claim-detail';
import { ClaimHeader } from './claim-header/claim-header';
import { tabFromParam } from './claim-detail-rules';
import { ClaimDetailState } from './claim-detail-state';
import { OverviewTab } from './overview-tab/overview-tab';
import { PartiesTab } from './parties-tab/parties-tab';

/** The dashboard, where Back goes when the claim was not opened from it (a link, a new claim). */
const DashboardUrl = `/${AppPaths.claims}`;

/**
 * The claim detail (spec s.11.3): the header, always visible, and five tabs. The claim id comes
 * from the route, the open tab from the `tab` query parameter, so a refresh or a shared link
 * opens the same tab. Reserves, Documents and Audit Log are placeholders until the next step.
 */
@Component({
  selector: 'app-claim-detail-page',
  imports: [
    MatButtonModule,
    MatIconModule,
    MatProgressBarModule,
    MatTabsModule,
    ClaimHeader,
    OverviewTab,
    PartiesTab,
  ],
  providers: [ClaimDetailState],
  templateUrl: './claim-detail-page.html',
  styleUrl: './claim-detail-page.scss',
})
export class ClaimDetailPage {
  protected readonly state = inject(ClaimDetailState);
  private readonly _route = inject(ActivatedRoute);
  private readonly _router = inject(Router);

  protected readonly labels = ClaimDetailLabels;
  protected readonly tabLabels = ClaimDetailTabLabels;
  /** The tabs built in a later step. */
  protected readonly placeholderTabs: readonly ClaimDetailTab[] = [
    'reserves',
    'documents',
    'audit',
  ];

  /** The dashboard URL the claim was opened from, with its filters (see ClaimsListPage). */
  private readonly _returnUrl = returnUrlFrom(inject(Location).getState());

  protected readonly tab = toSignal(
    this._route.queryParamMap.pipe(map((params) => tabFromParam(params.get(ClaimDetailTabParam)))),
    { initialValue: tabFromParam(this._route.snapshot.queryParamMap.get(ClaimDetailTabParam)) },
  );
  protected readonly tabIndex = computed(() => ClaimDetailTabs.indexOf(this.tab()));

  constructor() {
    this._route.paramMap
      .pipe(
        map((params) => params.get(AppPaths.claimIdParam)),
        filter((id): id is string => !!id),
        distinctUntilChanged(),
        takeUntilDestroyed(),
      )
      .subscribe((id) => this.state.load(id));
  }

  /**
   * Puts the picked tab in the URL. `replaceUrl` keeps tab clicks out of the history, so Back
   * leaves the claim (the same choice as the dashboard's filters, decisions.md F21).
   */
  protected selectTab(index: number): void {
    const tab = ClaimDetailTabs[index] ?? DefaultClaimDetailTab;
    if (tab === this.tab()) {
      return;
    }

    void this._router.navigate([], {
      relativeTo: this._route,
      queryParams: { [ClaimDetailTabParam]: tab === DefaultClaimDetailTab ? null : tab },
      queryParamsHandling: 'merge',
      replaceUrl: true,
    });
  }

  protected back(): void {
    void this._router.navigateByUrl(this._returnUrl);
  }
}

/** The return URL from the navigation state, when it is a dashboard URL; the dashboard otherwise. */
export function returnUrlFrom(state: unknown): string {
  const value =
    typeof state === 'object' && state !== null
      ? (state as Record<string, unknown>)[NavigationStateKeys.returnUrl]
      : null;
  return typeof value === 'string' && value.startsWith(DashboardUrl) ? value : DashboardUrl;
}
