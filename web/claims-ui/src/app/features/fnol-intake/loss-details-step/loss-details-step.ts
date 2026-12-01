import { DatePipe } from '@angular/common';
import { Component, computed, inject } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { ReactiveFormsModule } from '@angular/forms';
import { MatAutocompleteModule } from '@angular/material/autocomplete';
import { MatDatepickerModule } from '@angular/material/datepicker';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatSlideToggleModule } from '@angular/material/slide-toggle';
import { MatTimepickerModule } from '@angular/material/timepicker';
import { catchError, map, of, startWith } from 'rxjs';
import { CauseOfLossCode, Policy } from '../../../api/models';
import { ReferenceDataService } from '../../../api/reference-data.service';
import { DisplayDateFormat } from '../../../core/constants/display-labels';
import {
  FnolLabels,
  FnolLimits,
  InForceLabels,
  characterCountLabel,
} from '../../../core/constants/fnol-intake';
import { displayPolicy, policySearch } from '../../../shared/policy-search/policy-search';
import { fieldError, inForceStatus } from '../fnol-intake-form';
import { FnolIntakeState } from '../fnol-intake-state';

/**
 * Step 1, Policy & Loss Details (spec s.11.2): the policy typeahead with its in-force badge, the
 * Unknown Policy toggle, the loss date and time, the searchable cause of loss and the description
 * with its character counter.
 */
@Component({
  selector: 'app-loss-details-step',
  imports: [
    DatePipe,
    ReactiveFormsModule,
    MatAutocompleteModule,
    MatDatepickerModule,
    MatFormFieldModule,
    MatInputModule,
    MatSlideToggleModule,
    MatTimepickerModule,
  ],
  templateUrl: './loss-details-step.html',
  styleUrl: './loss-details-step.scss',
})
export class LossDetailsStep {
  protected readonly form = inject(FnolIntakeState).lossDetails;
  protected readonly labels = FnolLabels;
  protected readonly inForceLabels = InForceLabels;
  protected readonly dateFormat = DisplayDateFormat;
  protected readonly descriptionMinLength = FnolLimits.lossDescriptionMinLength;
  protected readonly fieldError = fieldError;
  /** The date picker offers no day after today (BR-C-01); the validator checks the time too. */
  protected readonly maxDate = new Date();

  /** The policy typeahead: the API's matches for the typed text (shared with Link policy). */
  protected readonly policyOptions = toSignal(
    policySearch(this.form.controls.policy.valueChanges),
    {
      initialValue: [] as Policy[],
    },
  );

  /** Every active cause of loss code, fetched once (a failed lookup gives an empty list). */
  private readonly _causes = toSignal(
    inject(ReferenceDataService)
      .causeOfLossCodes()
      .pipe(catchError(() => of([]))),
    { initialValue: [] as CauseOfLossCode[] },
  );

  private readonly _causeText = toSignal(
    this.form.controls.causeOfLossCode.valueChanges.pipe(
      startWith(this.form.controls.causeOfLossCode.value),
      map((value) => (typeof value === 'string' ? value.trim().toLowerCase() : '')),
    ),
    { initialValue: '' },
  );

  /** The searchable cause of loss dropdown: codes whose code, name or category contain the text. */
  protected readonly causeOptions = computed(() => {
    const text = this._causeText();
    return this._causes().filter((cause) =>
      [cause.code, cause.name, cause.perilCategory].some((part) =>
        part.toLowerCase().includes(text),
      ),
    );
  });

  protected readonly displayPolicy = displayPolicy;

  protected readonly displayCause = (value: CauseOfLossCode | string | null): string =>
    value && typeof value === 'object' ? `${value.code} · ${value.name}` : (value ?? '');

  /** The picked policy, or null while the user types or with Unknown Policy on. */
  protected selectedPolicy(): Policy | null {
    const value = this.form.controls.policy.value;
    return this.form.controls.policy.enabled && value && typeof value === 'object' ? value : null;
  }

  protected inForce(policy: Policy) {
    return inForceStatus(policy, this.form.controls.lossDate.value);
  }

  protected descriptionCount(): string {
    return characterCountLabel(
      this.form.controls.lossDescription.value.trim().length,
      this.descriptionMinLength,
    );
  }
}
