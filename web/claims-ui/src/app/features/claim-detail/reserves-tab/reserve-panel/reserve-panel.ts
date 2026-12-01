import { Component, DestroyRef, LOCALE_ID, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed, toSignal } from '@angular/core/rxjs-interop';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { MatSelectModule } from '@angular/material/select';
import { EMPTY, catchError, finalize, map, startWith, switchMap } from 'rxjs';
import {
  Guid,
  ReserveComponentSummary,
  ReserveComponentType,
  ReserveComponentTypes,
  ReserveSubmission,
  ReserveTransactionType,
  ReserveTransactionTypes,
} from '../../../../api/models';
import { ReferenceDataService } from '../../../../api/reference-data.service';
import { ReservesService } from '../../../../api/reserves.service';
import { ReserveComponentLabels } from '../../../../core/constants/display-labels';
import { ButtonSpinnerDiameter, lengthCounterLabel } from '../../../../core/constants/forms';
import { WholeMoneyDigits } from '../../../../core/constants/money';
import {
  ReserveLabels,
  ReserveLimits,
  ReserveTransactionTypeHints,
  ReserveTransactionTypeLabels,
  claimLimitWarning,
} from '../../../../core/constants/reserves';
import { problemDetailsOf } from '../../../../core/http/problem-details';
import { NotificationService } from '../../../../core/notifications/notification.service';
import { AuthorityIndicator } from '../../../../shared/authority-indicator/authority-indicator';
import { ConfirmDialogService } from '../../../../shared/confirm-dialog/confirm-dialog.service';
import { fieldError } from '../../../../shared/forms/field-error';
import { applyServerErrors } from '../../../../shared/forms/server-errors';
import { MoneyPipe, formatMoney } from '../../../../shared/pipes/money.pipe';
import { bookedAmount, exceedsClaimTotal, reserveAmountValidator } from '../reserve-rules';

/** What the Reserves tab gives the panel. */
export interface ReservePanelData {
  claimId: Guid;
  components: readonly ReserveComponentSummary[];
  reserveLimitOverride: boolean;
  /** The claim's approved total of the counted components (Indemnity, Expense, ALAE). */
  approvedTotal: number;
  /** A Manager may set the claim limit override (BR-R-05). */
  canSetOverride: boolean;
  /** Called after the override is set, so the tab reloads while the panel stays open. */
  overrideChanged: () => void;
}

/**
 * The Add Reserve slide-in panel (spec s.11.3 tab 3): Component, Amount, Reason and the real-time
 * authority indicator, plus the transaction type and, for a Manager, the claim limit override
 * (decisions.md F6). It closes with the API's answer after a successful submit.
 */
@Component({
  selector: 'app-reserve-panel',
  imports: [
    ReactiveFormsModule,
    MatButtonModule,
    MatDialogModule,
    MatFormFieldModule,
    MatIconModule,
    MatInputModule,
    MatProgressSpinnerModule,
    MatSelectModule,
    AuthorityIndicator,
    MoneyPipe,
  ],
  templateUrl: './reserve-panel.html',
  styleUrl: './reserve-panel.scss',
})
export class ReservePanel {
  protected readonly data = inject<ReservePanelData>(MAT_DIALOG_DATA);
  private readonly _dialogRef = inject<MatDialogRef<ReservePanel, ReserveSubmission>>(MatDialogRef);
  private readonly _reserves = inject(ReservesService);
  private readonly _confirm = inject(ConfirmDialogService);
  private readonly _notifications = inject(NotificationService);
  private readonly _destroyRef = inject(DestroyRef);

  protected readonly labels = ReserveLabels;
  protected readonly limits = ReserveLimits;
  protected readonly types = ReserveTransactionTypes;
  protected readonly typeLabels = ReserveTransactionTypeLabels;
  protected readonly typeHints = ReserveTransactionTypeHints;
  protected readonly componentTypes = ReserveComponentTypes;
  protected readonly componentLabels = ReserveComponentLabels;
  protected readonly spinnerDiameter = ButtonSpinnerDiameter;
  protected readonly fieldError = fieldError;
  protected readonly lengthCounter = lengthCounterLabel;
  protected readonly amountErrors = {
    amountZero: ReserveLabels.amountNotZero,
    amountPositive: ReserveLabels.amountPositive,
    amountTooLarge: ReserveLabels.amountTooLarge,
  };

  // The amount's validator reads the type and the component, so those two controls come first.
  private readonly _type = new FormControl<ReserveTransactionType>('Add', { nonNullable: true });
  private readonly _component = new FormControl<ReserveComponentType | null>(
    null,
    Validators.required,
  );

  // Control names match the API's fields, so applyServerErrors finds them without a mapping.
  protected readonly form = new FormGroup({
    transactionType: this._type,
    component: this._component,
    amount: new FormControl<number | null>(null, {
      validators: reserveAmountValidator(
        () => this._type.value,
        () => this._component.value,
      ),
    }),
    changeReason: new FormControl('', {
      nonNullable: true,
      validators: [Validators.required, Validators.maxLength(ReserveLimits.changeReasonMaxLength)],
    }),
  });

  /** The form's values as a signal, so the indicator and the Reverse line follow every change. */
  private readonly _value = toSignal(
    this.form.valueChanges.pipe(
      startWith(null),
      map(() => this.form.getRawValue()),
    ),
    { requireSync: true },
  );

  protected readonly isReverse = computed(() => this._value().transactionType === 'Reverse');
  /** The selected component's summary; undefined when it has no balance yet. */
  protected readonly selected = computed(() =>
    this.data.components.find((c) => c.componentType === this._value().component),
  );
  /** What the indicator and the limit warning rate: the typed amount, or minus the balance for a Reverse. */
  protected readonly bookedAmount = computed(() => {
    const value = this._value();
    // An invalid amount (zero, too many digits) rates nothing; its error under the field says why.
    return value.component && this.form.controls.amount.valid
      ? bookedAmount(value.transactionType, value.amount, this.selected())
      : null;
  });

  private readonly _limits = toSignal(inject(ReferenceDataService).reserveAuthority(), {
    initialValue: null,
  });
  private readonly _locale = inject(LOCALE_ID);

  /** The claim total warning while the booked amount would exceed the limit (BR-R-05). */
  protected readonly limitWarning = computed(() => {
    const limits = this._limits();
    const exceeds = exceedsClaimTotal(
      this._value().component,
      this.bookedAmount(),
      this.data.approvedTotal,
      limits,
      this.overrideOn(),
    );
    return exceeds && limits
      ? claimLimitWarning(
          formatMoney(limits.claimTotalLimit, this._locale, limits.currency, WholeMoneyDigits),
        )
      : null;
  });

  protected readonly saving = signal(false);
  protected readonly overrideOn = signal(this.data.reserveLimitOverride);
  protected readonly settingOverride = signal(false);

  constructor() {
    // The amount's rules depend on the type and the component, so check it again when they change.
    this.form.controls.transactionType.valueChanges.pipe(takeUntilDestroyed()).subscribe((type) => {
      const amount = this.form.controls.amount;
      if (type === 'Reverse') {
        amount.reset(null);
        amount.disable();
      } else {
        amount.enable();
      }
    });
    this.form.controls.component.valueChanges
      .pipe(takeUntilDestroyed())
      .subscribe(() => this.form.controls.amount.updateValueAndValidity());
  }

  protected submit(): void {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }

    const value = this.form.getRawValue();
    this.saving.set(true);
    this._reserves
      .submit(this.data.claimId, {
        component: value.component!,
        transactionType: value.transactionType,
        amount: value.transactionType === 'Reverse' ? null : value.amount,
        changeReason: value.changeReason.trim(),
      })
      .pipe(
        finalize(() => this.saving.set(false)),
        takeUntilDestroyed(this._destroyRef),
      )
      .subscribe({
        next: (submission) => this._dialogRef.close(submission),
        // The snackbar has shown the error; a 422's field messages also go under the fields.
        error: (error: unknown) => {
          const problem = problemDetailsOf(error);
          if (problem) {
            applyServerErrors(this.form, problem);
          }
        },
      });
  }

  protected setOverride(): void {
    this.settingOverride.set(true);
    this._confirm
      .confirm({
        title: this.labels.overrideTitle,
        message: this.labels.overrideMessage,
        confirmLabel: this.labels.setOverride,
      })
      .pipe(
        switchMap((result) =>
          result ? this._reserves.setLimitOverride(this.data.claimId) : EMPTY,
        ),
        // The error interceptor has shown the snackbar.
        catchError(() => EMPTY),
        finalize(() => this.settingOverride.set(false)),
        takeUntilDestroyed(this._destroyRef),
      )
      .subscribe(() => {
        this.overrideOn.set(true);
        this._notifications.success(this.labels.overrideSet);
        this.data.overrideChanged();
      });
  }
}
