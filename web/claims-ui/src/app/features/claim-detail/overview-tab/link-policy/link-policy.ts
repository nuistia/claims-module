import { Component, DestroyRef, inject, input, signal } from '@angular/core';
import { takeUntilDestroyed, toSignal } from '@angular/core/rxjs-interop';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { MatAutocompleteModule } from '@angular/material/autocomplete';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { EMPTY, catchError, finalize } from 'rxjs';
import { ClaimsService } from '../../../../api/claims.service';
import { Guid, Policy } from '../../../../api/models';
import { ClaimDetailLabels } from '../../../../core/constants/claim-detail';
import { ButtonSpinnerDiameter } from '../../../../core/constants/forms';
import { NotificationService } from '../../../../core/notifications/notification.service';
import { fieldError } from '../../../../shared/forms/field-error';
import { displayPolicy, policySearch } from '../../../../shared/policy-search/policy-search';
import { ClaimDetailState } from '../../claim-detail-state';

/** A value picked from the list: a Policy object, not typed text. */
function isPolicy(value: Policy | string | null): value is Policy {
  return value !== null && typeof value === 'object';
}

/**
 * Link policy (decisions.md F5, beyond spec s.11.3), shown while the claim has no policy: the
 * FNOL form's typeahead, then `PUT /api/claims/{id}/policy`. Reserves need a linked policy
 * (BR-C-06), so an "Unknown Policy" claim needs this step before any reserve.
 */
@Component({
  selector: 'app-link-policy',
  imports: [
    ReactiveFormsModule,
    MatAutocompleteModule,
    MatButtonModule,
    MatFormFieldModule,
    MatInputModule,
    MatProgressSpinnerModule,
  ],
  templateUrl: './link-policy.html',
  styleUrl: './link-policy.scss',
})
export class LinkPolicy {
  readonly claimId = input.required<Guid>();

  private readonly _state = inject(ClaimDetailState);
  private readonly _claims = inject(ClaimsService);
  private readonly _notifications = inject(NotificationService);
  private readonly _destroyRef = inject(DestroyRef);

  protected readonly labels = ClaimDetailLabels;
  protected readonly spinnerDiameter = ButtonSpinnerDiameter;
  protected readonly fieldError = fieldError;
  protected readonly displayPolicy = displayPolicy;
  protected readonly linking = signal(false);

  protected readonly policy = new FormControl<Policy | string | null>(null);
  protected readonly options = toSignal(policySearch(this.policy.valueChanges), {
    initialValue: [] as Policy[],
  });
  private readonly _value = toSignal(this.policy.valueChanges, { initialValue: null });

  /** Link is offered once a policy is picked from the list. */
  protected picked(): boolean {
    return isPolicy(this._value());
  }

  protected link(): void {
    const value = this.policy.value;
    if (!isPolicy(value) || this.linking()) {
      return;
    }

    this.linking.set(true);
    this._claims
      .linkPolicy(this.claimId(), value.id)
      .pipe(
        // The error interceptor has shown the snackbar.
        catchError(() => EMPTY),
        finalize(() => this.linking.set(false)),
        takeUntilDestroyed(this._destroyRef),
      )
      .subscribe(() => {
        this._notifications.success(this.labels.policyLinked);
        this._state.reload();
      });
  }
}
