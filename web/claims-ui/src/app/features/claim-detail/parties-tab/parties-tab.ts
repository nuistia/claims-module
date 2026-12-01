import { Component, DestroyRef, inject, input, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ReactiveFormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { MatTableModule } from '@angular/material/table';
import { MatTooltipModule } from '@angular/material/tooltip';
import { EMPTY, catchError, finalize, switchMap } from 'rxjs';
import { ClaimsService } from '../../../api/claims.service';
import { ClaimDetail, ClaimParty, Guid } from '../../../api/models';
import {
  ClaimDetailLabels,
  PartyColumns,
  removePartyMessage,
} from '../../../core/constants/claim-detail';
import { EmptyValue, PartyRoleLabels } from '../../../core/constants/display-labels';
import { ButtonSpinnerDiameter } from '../../../core/constants/forms';
import { problemDetailsOf } from '../../../core/http/problem-details';
import { NotificationService } from '../../../core/notifications/notification.service';
import { ConfirmDialogService } from '../../../shared/confirm-dialog/confirm-dialog.service';
import { applyServerErrors } from '../../../shared/forms/server-errors';
import { PartyFields } from '../../../shared/party-form/party-fields';
import {
  claimPartyName,
  contactLine,
  createPartyForm,
  toNewParty,
} from '../../../shared/party-form/party-form';
import { canRemoveParty } from '../claim-detail-rules';
import { ClaimDetailState } from '../claim-detail-state';

/**
 * Tab 2, Parties (spec s.11.3): every party with its role badge, name, contact details and
 * active / inactive status. Add Party opens an inline form; Remove soft-removes a party (it stays
 * listed as inactive) and is disabled for the last active Claimant (spec s.10.1).
 */
@Component({
  selector: 'app-parties-tab',
  imports: [
    ReactiveFormsModule,
    MatButtonModule,
    MatIconModule,
    MatProgressSpinnerModule,
    MatTableModule,
    MatTooltipModule,
    PartyFields,
  ],
  templateUrl: './parties-tab.html',
  styleUrl: './parties-tab.scss',
})
export class PartiesTab {
  readonly claim = input.required<ClaimDetail>();

  private readonly _state = inject(ClaimDetailState);
  private readonly _claims = inject(ClaimsService);
  private readonly _confirm = inject(ConfirmDialogService);
  private readonly _notifications = inject(NotificationService);
  private readonly _destroyRef = inject(DestroyRef);

  protected readonly locked = this._state.locked;
  protected readonly labels = ClaimDetailLabels;
  protected readonly columns = PartyColumns;
  protected readonly emptyValue = EmptyValue;
  protected readonly spinnerDiameter = ButtonSpinnerDiameter;
  protected readonly partyName = claimPartyName;
  protected readonly contactLine = contactLine;

  /** The inline Add Party form; open while `adding` is true. */
  protected readonly draft = createPartyForm();
  protected readonly adding = signal(false);
  protected readonly saving = signal(false);
  /** The party whose removal is running. */
  protected readonly removing = signal<Guid | null>(null);

  /** Typed here: mat-table's row variable (`let party`) is untyped in the template. */
  protected roleLabel(party: ClaimParty): string {
    return PartyRoleLabels[party.partyRole];
  }

  protected canRemove(party: ClaimParty): boolean {
    return canRemoveParty(party, this.claim().parties);
  }

  protected openForm(): void {
    this.draft.reset();
    this.adding.set(true);
  }

  protected cancel(): void {
    this.adding.set(false);
  }

  protected save(): void {
    if (this.draft.invalid) {
      this.draft.markAllAsTouched();
      return;
    }

    this.saving.set(true);
    this._claims
      .addParty(this.claim().id, toNewParty(this.draft))
      .pipe(
        finalize(() => this.saving.set(false)),
        takeUntilDestroyed(this._destroyRef),
      )
      .subscribe({
        next: () => {
          this.adding.set(false);
          this._notifications.success(this.labels.partyAdded);
          this._state.reload();
        },
        // The snackbar has shown the error; a 422's field messages also go under the fields.
        error: (error: unknown) => {
          const problem = problemDetailsOf(error);
          if (problem) {
            applyServerErrors(this.draft, problem);
          }
        },
      });
  }

  protected remove(party: ClaimParty): void {
    this.removing.set(party.id);
    this._confirm
      .confirm({
        title: this.labels.removeTitle,
        message: removePartyMessage(claimPartyName(party), PartyRoleLabels[party.partyRole]),
        confirmLabel: this.labels.removeConfirm,
        destructive: true,
      })
      .pipe(
        switchMap((result) =>
          result ? this._claims.removeParty(this.claim().id, party.id) : EMPTY,
        ),
        // The error interceptor has shown the snackbar.
        catchError(() => EMPTY),
        finalize(() => this.removing.set(null)),
        takeUntilDestroyed(this._destroyRef),
      )
      .subscribe(() => {
        this._notifications.success(this.labels.partyRemoved);
        this._state.reload();
      });
  }
}
