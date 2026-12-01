import { Component, inject } from '@angular/core';
import { FormControl, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { ConfirmDialogDefaults } from '../../core/constants/dialogs';

/** What the confirm dialog shows. */
export interface ConfirmDialogData {
  title: string;
  message: string;
  /** Optional list under the message, for example the Warning issues or a closing checklist. */
  details?: readonly string[];
  confirmLabel: string;
  cancelLabel?: string;
  /** Asks for a reason (reopen, waive, reject); the confirm button waits until it is valid. */
  reason?: { label: string; required: boolean; maxLength: number };
  /** Styles the confirm button as a destructive action. */
  destructive?: boolean;
}

/** The dialog's answer when confirmed; a cancelled dialog closes with `undefined`. */
export interface ConfirmDialogResult {
  reason: string | null;
}

/** A small confirmation dialog, opened through ConfirmDialogService. */
@Component({
  selector: 'app-confirm-dialog',
  imports: [
    MatDialogModule,
    MatButtonModule,
    MatFormFieldModule,
    MatInputModule,
    ReactiveFormsModule,
  ],
  templateUrl: './confirm-dialog.html',
  styleUrl: './confirm-dialog.scss',
})
export class ConfirmDialog {
  protected readonly data = inject<ConfirmDialogData>(MAT_DIALOG_DATA);
  private readonly _dialogRef =
    inject<MatDialogRef<ConfirmDialog, ConfirmDialogResult>>(MatDialogRef);

  protected readonly cancelLabel = this.data.cancelLabel ?? ConfirmDialogDefaults.cancelLabel;
  protected readonly reason = new FormControl('', {
    nonNullable: true,
    validators: this.data.reason
      ? [
          ...(this.data.reason.required ? [Validators.required] : []),
          Validators.maxLength(this.data.reason.maxLength),
        ]
      : [],
  });

  protected confirm(): void {
    if (this.reason.invalid) {
      this.reason.markAsTouched();
      return;
    }

    const reason = this.reason.value.trim();
    this._dialogRef.close({ reason: reason.length > 0 ? reason : null });
  }
}
