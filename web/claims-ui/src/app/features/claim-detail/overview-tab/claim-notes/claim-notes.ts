import { Component, DestroyRef, computed, effect, inject, input, signal } from '@angular/core';
import { takeUntilDestroyed, toSignal } from '@angular/core/rxjs-interop';
import { FormControl, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { finalize } from 'rxjs';
import { ClaimsService } from '../../../../api/claims.service';
import { ClaimDetail } from '../../../../api/models';
import {
  ClaimDetailLabels,
  ClaimDetailLimits,
  NotesTextareaRows,
} from '../../../../core/constants/claim-detail';
import { ButtonSpinnerDiameter, lengthCounterLabel } from '../../../../core/constants/forms';
import { problemDetailsOf, problemMessages } from '../../../../core/http/problem-details';
import { NotificationService } from '../../../../core/notifications/notification.service';
import { fieldError } from '../../../../shared/forms/field-error';
import { ServerErrorKey } from '../../../../shared/forms/server-errors';
import { ClaimDetailState } from '../../claim-detail-state';

/** The editable claim notes on the Overview tab (spec s.11.3), at most 4000 characters (B13). */
@Component({
  selector: 'app-claim-notes',
  imports: [
    ReactiveFormsModule,
    MatButtonModule,
    MatFormFieldModule,
    MatInputModule,
    MatProgressSpinnerModule,
  ],
  templateUrl: './claim-notes.html',
  styleUrl: './claim-notes.scss',
})
export class ClaimNotes {
  readonly claim = input.required<ClaimDetail>();

  private readonly _state = inject(ClaimDetailState);
  private readonly _claims = inject(ClaimsService);
  private readonly _notifications = inject(NotificationService);
  private readonly _destroyRef = inject(DestroyRef);

  protected readonly labels = ClaimDetailLabels;
  protected readonly maxLength = ClaimDetailLimits.notesMaxLength;
  protected readonly rows = NotesTextareaRows;
  protected readonly spinnerDiameter = ButtonSpinnerDiameter;
  protected readonly fieldError = fieldError;
  protected readonly saving = signal(false);

  protected readonly notes = new FormControl('', {
    nonNullable: true,
    validators: Validators.maxLength(this.maxLength),
  });

  /** The saved notes. A computed signal only changes when the text does, not on every reload. */
  private readonly _savedNotes = computed(() => this.claim().notes ?? '');
  private readonly _text = toSignal(this.notes.valueChanges, { initialValue: '' });

  /** Save is offered only for a changed, valid text on a claim that can still be edited. */
  protected readonly canSave = computed(
    () =>
      !this.saving() &&
      !this._state.locked() &&
      this._text().trim() !== this._savedNotes().trim() &&
      this._text().length <= this.maxLength,
  );

  constructor() {
    // Show the saved text, again after it changes on the server; a reload for another reason
    // keeps what the user is typing.
    effect(() => this.notes.setValue(this._savedNotes()));
    effect(() => (this._state.locked() ? this.notes.disable() : this.notes.enable()));
  }

  protected counter(): string {
    return lengthCounterLabel(this._text().length, this.maxLength);
  }

  protected save(): void {
    if (!this.canSave()) {
      return;
    }

    const text = this.notes.value.trim();
    this.saving.set(true);
    this._claims
      .updateNotes(this.claim().id, text.length > 0 ? text : null)
      .pipe(
        finalize(() => this.saving.set(false)),
        takeUntilDestroyed(this._destroyRef),
      )
      .subscribe({
        next: () => {
          this._notifications.success(this.labels.notesSaved);
          this._state.reload();
        },
        // The snackbar has shown the error; a 422's messages also go under the field (the
        // request has only this one field).
        error: (error: unknown) => {
          const problem = problemDetailsOf(error);
          const messages = problem ? problemMessages(problem) : [];
          if (messages.length > 0) {
            this.notes.setErrors({ [ServerErrorKey]: messages.join(' ') });
            this.notes.markAsTouched();
          }
        },
      });
  }
}
