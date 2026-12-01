import { Clipboard } from '@angular/cdk/clipboard';
import { DatePipe } from '@angular/common';
import { Component, DestroyRef, computed, inject, input, signal } from '@angular/core';
import { takeUntilDestroyed, toSignal } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatDialog } from '@angular/material/dialog';
import { MatIconModule } from '@angular/material/icon';
import { MatMenuModule } from '@angular/material/menu';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { MatTooltipModule } from '@angular/material/tooltip';
import { EMPTY, Observable, catchError, finalize, map, of, switchMap, tap } from 'rxjs';
import { ClaimsService } from '../../../api/claims.service';
import { ClaimDetail, ClaimStatus } from '../../../api/models';
import { ReferenceDataService } from '../../../api/reference-data.service';
import { ReservesService } from '../../../api/reserves.service';
import { AuthService } from '../../../core/auth/auth.service';
import {
  ClaimDetailLabels,
  StatusActionLabels,
  roleRequiredLabel,
  statusChangedMessage,
} from '../../../core/constants/claim-detail';
import { ConfirmDialogWidth } from '../../../core/constants/dialogs';
import {
  ClaimStatusLabels,
  DisplayDateTimeFormat,
  EmptyValue,
} from '../../../core/constants/display-labels';
import { ButtonSpinnerDiameter } from '../../../core/constants/forms';
import { NotificationService } from '../../../core/notifications/notification.service';
import { SlaMarker } from '../../../shared/sla-marker/sla-marker';
import { StatusBadge } from '../../../shared/status-badge/status-badge';
import { ClosingCheck, closingChecks, nextStatusOptions } from '../claim-detail-rules';
import { ClaimDetailState } from '../claim-detail-state';
import {
  StatusChangeDialog,
  StatusChangeDialogData,
  StatusChangeDialogResult,
} from '../status-change-dialog/status-change-dialog';

/**
 * The claim header (spec s.11.3), always visible: the claim number with a copy button, the status
 * badge, the SLA marker (decisions.md F7), policy and client, loss date and cause, the assigned
 * handler, and Change status with the valid next statuses (spec s.4.2).
 */
@Component({
  selector: 'app-claim-header',
  imports: [
    DatePipe,
    MatButtonModule,
    MatIconModule,
    MatMenuModule,
    MatProgressSpinnerModule,
    MatTooltipModule,
    SlaMarker,
    StatusBadge,
  ],
  templateUrl: './claim-header.html',
  styleUrl: './claim-header.scss',
})
export class ClaimHeader {
  readonly claim = input.required<ClaimDetail>();

  private readonly _state = inject(ClaimDetailState);
  private readonly _claims = inject(ClaimsService);
  private readonly _reserves = inject(ReservesService);
  private readonly _auth = inject(AuthService);
  private readonly _dialog = inject(MatDialog);
  private readonly _clipboard = inject(Clipboard);
  private readonly _notifications = inject(NotificationService);
  private readonly _destroyRef = inject(DestroyRef);

  protected readonly labels = ClaimDetailLabels;
  protected readonly actionLabels = StatusActionLabels;
  protected readonly dateTimeFormat = DisplayDateTimeFormat;
  protected readonly emptyValue = EmptyValue;
  protected readonly spinnerDiameter = ButtonSpinnerDiameter;
  protected readonly roleRequiredLabel = roleRequiredLabel;
  protected readonly changing = signal(false);

  /** Every status with its next statuses, fetched once; a failed lookup gives an empty menu. */
  private readonly _statuses = toSignal(
    inject(ReferenceDataService)
      .claimStatuses()
      .pipe(catchError(() => of([]))),
    { initialValue: [] },
  );

  /** The menu: the valid next statuses, those the user's role can't make disabled. */
  protected readonly options = computed(() =>
    nextStatusOptions(this._statuses(), this.claim().status, this._auth.role()),
  );

  protected copyNumber(): void {
    if (this._clipboard.copy(this.claim().claimNumber)) {
      this._notifications.info(this.labels.copied);
    }
  }

  /**
   * Closing first loads the reserves for the checklist, then every move asks for confirmation in
   * the dialog. The button shows the loading state while a request runs, not while the dialog is
   * open. On success the claim is loaded again, so the header shows the new status.
   */
  protected changeStatus(target: ClaimStatus): void {
    const claim = this.claim();
    this.changing.set(true);

    this.closingChecks(claim, target)
      .pipe(
        tap(() => this.changing.set(false)),
        switchMap((checks) => this.confirm(claim, target, checks)),
        tap((result) => this.changing.set(result !== undefined)),
        switchMap((result) =>
          result
            ? this._claims.changeStatus(claim.id, {
                targetStatus: target,
                reason: result.reason,
                confirmOpenReserves: result.confirmOpenReserves,
              })
            : EMPTY,
        ),
        // The error interceptor has shown the snackbar (a 422 lists the blocking conditions).
        catchError(() => EMPTY),
        finalize(() => this.changing.set(false)),
        takeUntilDestroyed(this._destroyRef),
      )
      .subscribe(() => {
        this._notifications.success(
          target === 'Reopened'
            ? this.labels.reopened
            : statusChangedMessage(ClaimStatusLabels[target]),
        );
        this._state.reload();
      });
  }

  private closingChecks(
    claim: ClaimDetail,
    target: ClaimStatus,
  ): Observable<ClosingCheck[] | null> {
    return target === 'Closed'
      ? this._reserves.get(claim.id).pipe(map((reserves) => closingChecks(claim, reserves)))
      : of(null);
  }

  private confirm(claim: ClaimDetail, target: ClaimStatus, checks: ClosingCheck[] | null) {
    return this._dialog
      .open<StatusChangeDialog, StatusChangeDialogData, StatusChangeDialogResult>(
        StatusChangeDialog,
        {
          data: { claimNumber: claim.claimNumber, from: claim.status, target, checks },
          width: ConfirmDialogWidth,
        },
      )
      .afterClosed();
  }
}
