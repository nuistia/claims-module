import { HttpErrorResponse, HttpStatusCode } from '@angular/common/http';
import { Injectable, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Subject, catchError, of, switchMap, tap } from 'rxjs';
import { ClaimsService } from '../../api/claims.service';
import { ClaimDetail, Guid } from '../../api/models';
import { isLocked } from './claim-detail-rules';

/**
 * The claim on screen, shared by the header and the tabs. The page provides it, so each visit gets
 * its own. After every successful command a component calls `reload()`: the screen then shows
 * what the server holds (new status, audit fields, resolved issues) instead of patching a copy.
 */
@Injectable()
export class ClaimDetailState {
  private readonly _claims = inject(ClaimsService);
  private readonly _load$ = new Subject<Guid>();
  private _id: Guid | null = null;

  private readonly _claim = signal<ClaimDetail | null>(null);
  private readonly _loading = signal(false);
  private readonly _notFound = signal(false);

  readonly claim = this._claim.asReadonly();
  readonly loading = this._loading.asReadonly();
  readonly notFound = this._notFound.asReadonly();
  /** Closed and Withdrawn claims can't be edited (decisions.md B14). */
  readonly locked = computed(() => {
    const claim = this._claim();
    return claim !== null && isLocked(claim.status);
  });

  constructor() {
    // switchMap drops the answer of an older load when a newer one starts, so a slow response
    // can't replace the claim with an older copy.
    this._load$
      .pipe(
        tap(() => this._loading.set(true)),
        switchMap((id) =>
          this._claims.get(id).pipe(
            catchError((error: unknown) => {
              // The error interceptor has shown the snackbar; a 404 also shows "Claim not found".
              if (error instanceof HttpErrorResponse && error.status === HttpStatusCode.NotFound) {
                this._notFound.set(true);
                this._claim.set(null);
              }

              return of(null);
            }),
          ),
        ),
        takeUntilDestroyed(),
      )
      .subscribe((claim) => {
        this._loading.set(false);
        if (claim) {
          this._notFound.set(false);
          this._claim.set(claim);
        }
      });
  }

  /** Loads a claim; another id clears the one on screen first. */
  load(id: Guid): void {
    if (id !== this._id) {
      this._claim.set(null);
      this._notFound.set(false);
    }

    this._id = id;
    this._load$.next(id);
  }

  /** Loads the current claim again, after a command changed it. */
  reload(): void {
    if (this._id) {
      this._load$.next(this._id);
    }
  }
}
