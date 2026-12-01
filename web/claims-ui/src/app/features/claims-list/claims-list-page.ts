import { DatePipe } from '@angular/common';
import { Component, inject, signal } from '@angular/core';
import { takeUntilDestroyed, toSignal } from '@angular/core/rxjs-interop';
import { FormControl, FormGroup, ReactiveFormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { provideNativeDateAdapter } from '@angular/material/core';
import { MatDatepickerModule } from '@angular/material/datepicker';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatPaginatorModule, PageEvent } from '@angular/material/paginator';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSelectModule } from '@angular/material/select';
import { MatTableModule } from '@angular/material/table';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import {
  catchError,
  debounceTime,
  distinctUntilChanged,
  filter,
  map,
  of,
  switchMap,
  tap,
} from 'rxjs';
import { ClaimsService } from '../../api/claims.service';
import { ClaimStatus, ClaimStatuses, ClaimSummary, PagedResult } from '../../api/models';
import { ReferenceDataService } from '../../api/reference-data.service';
import { AppPaths, NavigationStateKeys } from '../../core/constants/app-paths';
import {
  ClaimsFilterDebounceMs,
  ClaimsListColumns,
  ClaimsListLabels,
  ClaimsPageSizeOptions,
  FirstPage,
  claimCountLabel,
} from '../../core/constants/claims-list';
import {
  ClaimStatusLabels,
  DisplayDateFormat,
  EmptyValue,
} from '../../core/constants/display-labels';
import { MoneyPipe } from '../../shared/pipes/money.pipe';
import { SlaMarker } from '../../shared/sla-marker/sla-marker';
import { StatusBadge } from '../../shared/status-badge/status-badge';
import {
  ClaimsListFilters,
  ClaimsListState,
  NoFilters,
  fromIsoDate,
  hasActiveFilters,
  sameState,
  stateFromParams,
  toIsoDate,
  toListQuery,
  toQueryParams,
} from './claims-list-state';

/**
 * The claims dashboard (spec s.11.1): a filter bar, a paginated table of claims and the Log New
 * Claim button. The URL is the single source of truth for the filters and the page: the form and
 * the paginator only change the URL, and every URL change loads the matching page. So a refresh,
 * the Back button and a shared link all show the same list.
 */
@Component({
  selector: 'app-claims-list-page',
  imports: [
    DatePipe,
    ReactiveFormsModule,
    RouterLink,
    MatButtonModule,
    MatDatepickerModule,
    MatFormFieldModule,
    MatIconModule,
    MatInputModule,
    MatPaginatorModule,
    MatProgressBarModule,
    MatSelectModule,
    MatTableModule,
    MoneyPipe,
    SlaMarker,
    StatusBadge,
  ],
  // The date range picker works with plain JavaScript Dates.
  providers: [provideNativeDateAdapter()],
  templateUrl: './claims-list-page.html',
  styleUrl: './claims-list-page.scss',
})
export class ClaimsListPage {
  private readonly _claims = inject(ClaimsService);
  private readonly _route = inject(ActivatedRoute);
  private readonly _router = inject(Router);

  protected readonly labels = ClaimsListLabels;
  protected readonly columns = ClaimsListColumns;
  protected readonly pageSizeOptions = ClaimsPageSizeOptions;
  protected readonly statuses = ClaimStatuses;
  protected readonly statusLabels = ClaimStatusLabels;
  protected readonly dateFormat = DisplayDateFormat;
  protected readonly emptyValue = EmptyValue;
  protected readonly newClaimLink = ['/', AppPaths.claims, AppPaths.newClaim];
  protected readonly countLabel = claimCountLabel;

  /**
   * The cause of loss dropdown. toSignal rethrows an Observable's error when the signal is read, so
   * a failed lookup becomes an empty list (the snackbar has already reported it) instead of
   * breaking the page.
   */
  protected readonly causeOfLossCodes = toSignal(
    inject(ReferenceDataService)
      .causeOfLossCodes()
      .pipe(catchError(() => of([]))),
    { initialValue: [] },
  );

  /** The state in the URL, emitted again only when it asks for a different page of claims. */
  private readonly _state$ = this._route.queryParamMap.pipe(
    map(stateFromParams),
    distinctUntilChanged(sameState),
  );
  protected readonly state = toSignal(this._state$, {
    initialValue: stateFromParams(this._route.snapshot.queryParamMap),
  });

  protected readonly loading = signal(false);
  protected readonly result = signal<PagedResult<ClaimSummary> | null>(null);

  protected readonly form = new FormGroup({
    status: new FormControl<ClaimStatus[]>([], { nonNullable: true }),
    dateFrom: new FormControl<Date | null>(null),
    dateTo: new FormControl<Date | null>(null),
    assignedHandler: new FormControl('', { nonNullable: true }),
    causeOfLossCode: new FormControl<string | null>(null),
  });

  constructor() {
    this.setForm(this.state().filters);

    // URL → API. switchMap drops the answer of an older request when a newer one starts, so a
    // slow response can never overwrite the list for the latest filters.
    this._state$
      .pipe(
        tap(() => this.loading.set(true)),
        // The error interceptor has already shown the snackbar; keep the rows we have.
        switchMap((state) =>
          this._claims.list(toListQuery(state)).pipe(catchError(() => of(null))),
        ),
        takeUntilDestroyed(),
      )
      .subscribe((result) => {
        this.loading.set(false);
        if (result) {
          this.showResult(result);
        }
      });

    // Form → URL, once the user stops typing; a reset to page 1, because the old page may not exist.
    this.form.valueChanges
      .pipe(
        debounceTime(ClaimsFilterDebounceMs),
        filter(() => this.form.valid),
        takeUntilDestroyed(),
      )
      .subscribe(() =>
        this.navigate({ ...this.state(), filters: this.formFilters(), page: FirstPage }),
      );
  }

  protected hasFilters(): boolean {
    return hasActiveFilters(this.state().filters);
  }

  protected clearFilters(): void {
    this.setForm(NoFilters);
    this.navigate({ ...this.state(), filters: NoFilters, page: FirstPage });
  }

  protected changePage(event: PageEvent): void {
    this.navigate({ ...this.state(), page: event.pageIndex + FirstPage, pageSize: event.pageSize });
  }

  /** Opens the claim; its Back link returns to this URL, so the filters and the page are kept. */
  protected openClaim(claim: ClaimSummary): void {
    void this._router.navigate(['/', AppPaths.claims, claim.id], {
      state: { [NavigationStateKeys.returnUrl]: this._router.url },
    });
  }

  private showResult(result: PagedResult<ClaimSummary>): void {
    // A page past the end (an old link, or the last row filtered away): go to the last page.
    if (result.items.length === 0 && result.totalCount > 0 && result.page > result.totalPages) {
      this.navigate({ ...this.state(), page: result.totalPages });
      return;
    }

    this.result.set(result);
  }

  /** Replaces the URL instead of adding history entries, so Back leaves the dashboard. */
  private navigate(state: ClaimsListState): void {
    if (sameState(state, this.state())) {
      return;
    }

    void this._router.navigate([], {
      relativeTo: this._route,
      queryParams: toQueryParams(state),
      replaceUrl: true,
    });
  }

  private formFilters(): ClaimsListFilters {
    const value = this.form.getRawValue();
    return {
      status: value.status,
      dateFrom: toIsoDate(value.dateFrom),
      dateTo: toIsoDate(value.dateTo),
      assignedHandler: value.assignedHandler,
      causeOfLossCode: value.causeOfLossCode,
    };
  }

  private setForm(filters: ClaimsListFilters): void {
    this.form.setValue(
      {
        status: filters.status,
        dateFrom: fromIsoDate(filters.dateFrom),
        dateTo: fromIsoDate(filters.dateTo),
        assignedHandler: filters.assignedHandler,
        causeOfLossCode: filters.causeOfLossCode,
      },
      { emitEvent: false },
    );
  }
}
