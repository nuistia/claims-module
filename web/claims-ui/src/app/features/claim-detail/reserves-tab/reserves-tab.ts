import {
  Component,
  DestroyRef,
  Injector,
  LOCALE_ID,
  computed,
  inject,
  input,
  signal,
} from '@angular/core';
import { DatePipe } from '@angular/common';
import { rxResource, takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatDialog } from '@angular/material/dialog';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { MatTableModule } from '@angular/material/table';
import { MatTooltipModule } from '@angular/material/tooltip';
import { EMPTY, Observable, catchError, finalize, switchMap } from 'rxjs';
import {
  ClaimDetail,
  Guid,
  ReserveComponentSummary,
  ReserveComponentTypes,
  ReserveSubmission,
  ReserveTransaction,
} from '../../../api/models';
import { ReservesService } from '../../../api/reserves.service';
import { AuthService } from '../../../core/auth/auth.service';
import {
  DisplayDateTimeFormat,
  EmptyValue,
  ReserveComponentLabels,
} from '../../../core/constants/display-labels';
import { ButtonSpinnerDiameter } from '../../../core/constants/forms';
import {
  ApprovalStatusLabels,
  ApproverRoleLabels,
  PostingStatusLabels,
  ReserveHistoryColumns,
  ReserveLabels,
  ReserveLimits,
  ReservePanelWidth,
  approveMessage,
  approverRequiredLabel,
  rejectMessage,
} from '../../../core/constants/reserves';
import { NotificationService } from '../../../core/notifications/notification.service';
import { ConfirmDialogService } from '../../../shared/confirm-dialog/confirm-dialog.service';
import { MoneyPipe, formatMoney } from '../../../shared/pipes/money.pipe';
import { ClaimDetailState } from '../claim-detail-state';
import { ReservePanel, ReservePanelData } from './reserve-panel/reserve-panel';
import { approvalBlock, canRetract } from './reserve-rules';

/** One summary card: a component with its balance, zero when it has none yet. */
interface ReserveCard {
  type: (typeof ReserveComponentTypes)[number];
  summary: ReserveComponentSummary | undefined;
}

/**
 * Tab 3, Reserves (spec s.11.3): a summary card per component, the transaction history with the
 * approval actions and the GL posting badge, and the Add Reserve panel. The tab loads its own data
 * (`GET /api/claims/{id}/reserves`); after every command it loads it again and reloads the claim,
 * so the header's total and the history show what the server holds.
 */
@Component({
  selector: 'app-reserves-tab',
  imports: [
    DatePipe,
    MatButtonModule,
    MatIconModule,
    MatProgressSpinnerModule,
    MatTableModule,
    MatTooltipModule,
    MoneyPipe,
  ],
  templateUrl: './reserves-tab.html',
  styleUrl: './reserves-tab.scss',
})
export class ReservesTab {
  readonly claim = input.required<ClaimDetail>();

  private readonly _state = inject(ClaimDetailState);
  private readonly _reserves = inject(ReservesService);
  private readonly _auth = inject(AuthService);
  private readonly _dialog = inject(MatDialog);
  private readonly _confirm = inject(ConfirmDialogService);
  private readonly _notifications = inject(NotificationService);
  private readonly _injector = inject(Injector);
  private readonly _destroyRef = inject(DestroyRef);
  private readonly _locale = inject(LOCALE_ID);

  protected readonly labels = ReserveLabels;
  protected readonly columns = ReserveHistoryColumns;
  protected readonly componentLabels = ReserveComponentLabels;
  protected readonly approvalLabels = ApprovalStatusLabels;
  protected readonly postingLabels = PostingStatusLabels;
  protected readonly dateTimeFormat = DisplayDateTimeFormat;
  protected readonly emptyValue = EmptyValue;
  protected readonly spinnerDiameter = ButtonSpinnerDiameter;
  /** Locked claims take no new reserves and no approvals; reject and retract still work (B21). */
  protected readonly locked = this._state.locked;

  /**
   * The claim's reserves. rxResource subscribes to `stream` whenever `params` changes (another
   * claim) or `reload()` is called, and drops the answer of an older request.
   */
  protected readonly reserves = rxResource({
    params: () => this.claim().id,
    stream: ({ params }) => this._reserves.get(params),
  });

  protected readonly cards = computed<ReserveCard[]>(() => {
    const components = this.reserves.hasValue() ? this.reserves.value().components : [];
    return ReserveComponentTypes.map((type) => ({
      type,
      summary: components.find((c) => c.componentType === type),
    }));
  });

  /** Reserves need a linked policy (spec s.6, BR-C-06). */
  protected readonly needsPolicy = computed(() => this.claim().policyId === null);
  protected readonly isApprover = computed(() => this._auth.role() !== 'Handler');

  /** The transaction whose command is running; its row's buttons show the spinner. */
  protected readonly busy = signal<Guid | null>(null);

  /** Typed here: mat-table's row variable (`let row`) is untyped in the template. */
  protected row(transaction: ReserveTransaction): ReserveTransaction {
    return transaction;
  }

  /** Why Approve and Reject are disabled on a row, or an empty hint when they aren't. */
  protected approvalHint(transaction: ReserveTransaction): string {
    switch (approvalBlock(transaction, this._auth.role(), this._auth.userId())) {
      case 'own':
        return this.labels.ownSubmission;
      case 'authority':
        return approverRequiredLabel(ApproverRoleLabels[transaction.requiredAuthority]);
      default:
        return '';
    }
  }

  protected canApprove(transaction: ReserveTransaction): boolean {
    return approvalBlock(transaction, this._auth.role(), this._auth.userId()) === null;
  }

  protected canRetract(transaction: ReserveTransaction): boolean {
    return canRetract(transaction, this._auth.userId());
  }

  protected openPanel(): void {
    const reserves = this.reserves.hasValue() ? this.reserves.value() : null;
    const data: ReservePanelData = {
      claimId: this.claim().id,
      components: reserves?.components ?? [],
      reserveLimitOverride: reserves?.reserveLimitOverride ?? this.claim().reserveLimitOverride,
      approvedTotal: reserves?.totalReserves ?? this.claim().totalReserves,
      canSetOverride: this._auth.role() === 'Manager',
      overrideChanged: () => this.refresh(),
    };

    this._dialog
      .open<ReservePanel, ReservePanelData, ReserveSubmission>(ReservePanel, {
        data,
        injector: this._injector,
        width: ReservePanelWidth,
        height: '100%',
        position: { right: '0' },
        panelClass: 'side-panel',
        // The panel slides in with its own animation.
        enterAnimationDuration: 0,
        autoFocus: 'first-tabbable',
      })
      .afterClosed()
      .pipe(takeUntilDestroyed(this._destroyRef))
      .subscribe((submission) => {
        if (!submission) {
          return;
        }

        this._notifications.success(
          submission.transaction.approvalStatus === 'PendingApproval'
            ? this.labels.submittedForApproval
            : this.labels.submitted,
        );
        submission.warnings.forEach((warning) => this._notifications.warning(warning));
        this.refresh();
      });
  }

  protected approve(transaction: ReserveTransaction): void {
    const amount = formatMoney(transaction.amount, this._locale, transaction.currency);
    this.run(
      transaction,
      this._confirm
        .confirm({
          title: this.labels.approve,
          message: approveMessage(amount, ReserveComponentLabels[transaction.componentType]),
          confirmLabel: this.labels.approve,
        })
        .pipe(
          switchMap((result) =>
            result ? this._reserves.approve(this.claim().id, transaction.id) : EMPTY,
          ),
        ),
      this.labels.approved,
    );
  }

  protected reject(transaction: ReserveTransaction): void {
    this.run(
      transaction,
      this._confirm
        .confirm({
          title: this.labels.rejectTitle,
          message: rejectMessage(
            formatMoney(transaction.amount, this._locale, transaction.currency),
            ReserveComponentLabels[transaction.componentType],
          ),
          confirmLabel: this.labels.reject,
          reason: {
            label: this.labels.rejectReason,
            required: true,
            maxLength: ReserveLimits.rejectionReasonMaxLength,
          },
          destructive: true,
        })
        .pipe(
          switchMap((result) =>
            result
              ? this._reserves.reject(this.claim().id, transaction.id, {
                  rejectionReason: result.reason ?? '',
                })
              : EMPTY,
          ),
        ),
      this.labels.rejected,
    );
  }

  protected retract(transaction: ReserveTransaction): void {
    this.run(
      transaction,
      this._confirm
        .confirm({
          title: this.labels.retractTitle,
          message: this.labels.retractMessage,
          confirmLabel: this.labels.retract,
          destructive: true,
        })
        .pipe(
          switchMap((result) =>
            result ? this._reserves.retract(this.claim().id, transaction.id) : EMPTY,
          ),
        ),
      this.labels.retracted,
    );
  }

  /** Queues the failed GL posting again, with the same idempotency key (spec s.12.1). */
  protected retry(transaction: ReserveTransaction): void {
    this.run(
      transaction,
      this._reserves.retryPosting(this.claim().id, transaction.id),
      this.labels.retryQueued,
    );
  }

  /** Runs a row command with its button busy; on success shows `message` and reloads. */
  private run(
    transaction: ReserveTransaction,
    command: Observable<unknown>,
    message: string,
  ): void {
    this.busy.set(transaction.id);
    command
      .pipe(
        // The error interceptor has shown the snackbar.
        catchError(() => EMPTY),
        finalize(() => this.busy.set(null)),
        takeUntilDestroyed(this._destroyRef),
      )
      .subscribe(() => {
        this._notifications.success(message);
        this.refresh();
      });
  }

  private refresh(): void {
    this.reserves.reload();
    this._state.reload();
  }
}
