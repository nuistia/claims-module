import { Component, computed, inject } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { map, startWith } from 'rxjs';
import { ClaimStatus } from '../../../api/models';
import {
  ClaimDetailLabels,
  ClaimDetailLimits,
  statusChangeMessage,
  statusChangeTitle,
} from '../../../core/constants/claim-detail';
import { ClaimStatusLabels } from '../../../core/constants/display-labels';
import { lengthCounterLabel } from '../../../core/constants/forms';
import {
  ClosingCheck,
  closesWithOpenReserves,
  closingBlocked,
  statusReasonRule,
} from '../claim-detail-rules';

/** What the status dialog shows. */
export interface StatusChangeDialogData {
  claimNumber: string;
  from: ClaimStatus;
  target: ClaimStatus;
  /** The closing checklist (spec s.4.3); null for every move but Closed. */
  checks: ClosingCheck[] | null;
}

/** The confirmed change; a cancelled dialog closes with `undefined`. */
export interface StatusChangeDialogResult {
  reason: string | null;
  /** CC-04: the user confirmed closing with open reserves. */
  confirmOpenReserves: boolean;
}

/**
 * Confirms a status change (spec s.11.3). Closing shows the pre-flight checklist CC-01 to CC-04
 * and can't be confirmed while a blocking item fails; closing with open reserves needs a ticked
 * confirmation and a justification (CC-04). Withdraw and Reopen need a reason (spec s.4.2).
 */
@Component({
  selector: 'app-status-change-dialog',
  imports: [
    ReactiveFormsModule,
    MatButtonModule,
    MatCheckboxModule,
    MatDialogModule,
    MatFormFieldModule,
    MatIconModule,
    MatInputModule,
  ],
  templateUrl: './status-change-dialog.html',
  styleUrl: './status-change-dialog.scss',
})
export class StatusChangeDialog {
  protected readonly data = inject<StatusChangeDialogData>(MAT_DIALOG_DATA);
  private readonly _dialogRef =
    inject<MatDialogRef<StatusChangeDialog, StatusChangeDialogResult>>(MatDialogRef);

  protected readonly labels = ClaimDetailLabels;
  protected readonly maxLength = ClaimDetailLimits.statusReasonMaxLength;
  protected readonly title = statusChangeTitle(ClaimStatusLabels[this.data.target]);
  protected readonly message = statusChangeMessage(
    this.data.claimNumber,
    ClaimStatusLabels[this.data.from],
    ClaimStatusLabels[this.data.target],
  );
  protected readonly isReopen = this.data.target === 'Reopened';
  protected readonly blocked = closingBlocked(this.data.checks);
  protected readonly needsConfirmation = closesWithOpenReserves(this.data.checks);
  protected readonly reasonRule = statusReasonRule(
    this.data.target,
    this.data.checks,
    ClaimDetailLabels.openReservesJustification,
  );

  protected readonly form = new FormGroup({
    reason: new FormControl('', {
      nonNullable: true,
      validators: [
        ...(this.reasonRule.required ? [Validators.required] : []),
        Validators.maxLength(this.maxLength),
      ],
    }),
    confirmOpenReserves: new FormControl(false, {
      nonNullable: true,
      validators: this.needsConfirmation ? Validators.requiredTrue : [],
    }),
  });

  private readonly _formValid = toSignal(
    this.form.statusChanges.pipe(
      startWith(this.form.status),
      map(() => this.form.valid),
    ),
    { initialValue: this.form.valid },
  );

  /** A blocked close or an invalid form can't be confirmed. */
  protected readonly canConfirm = computed(() => !this.blocked && this._formValid());

  protected reasonCounter(): string {
    return lengthCounterLabel(this.form.controls.reason.value.length, this.maxLength);
  }

  protected confirm(): void {
    if (!this.canConfirm()) {
      this.form.markAllAsTouched();
      return;
    }

    const { reason, confirmOpenReserves } = this.form.getRawValue();
    const trimmed = reason.trim();
    this._dialogRef.close({
      reason: trimmed.length > 0 ? trimmed : null,
      confirmOpenReserves: this.needsConfirmation && confirmOpenReserves,
    });
  }
}
