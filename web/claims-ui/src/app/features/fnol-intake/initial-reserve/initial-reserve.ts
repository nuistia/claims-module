import { Component, computed, inject } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { ReactiveFormsModule } from '@angular/forms';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { ReserveComponentTypes } from '../../../api/models';
import { ReserveComponentLabels } from '../../../core/constants/display-labels';
import { FnolLabels } from '../../../core/constants/fnol-intake';
import { AuthorityIndicator } from '../../../shared/authority-indicator/authority-indicator';
import { fieldError } from '../fnol-intake-form';
import { FnolIntakeState } from '../fnol-intake-state';

/**
 * Step 3's optional initial reserve (spec s.11.2): a component and an amount, with the real-time
 * authority indicator. With Unknown Policy on, the section stays visible but disabled, with a note
 * (BR-C-06; ARCHITECTURE 10, item 4).
 */
@Component({
  selector: 'app-initial-reserve',
  imports: [
    ReactiveFormsModule,
    MatFormFieldModule,
    MatInputModule,
    MatSelectModule,
    AuthorityIndicator,
  ],
  templateUrl: './initial-reserve.html',
  styleUrl: './initial-reserve.scss',
})
export class InitialReserve {
  private readonly _state = inject(FnolIntakeState);
  protected readonly form = this._state.reserve.controls.initialReserve;

  /** Read from step 1 as a signal, so this section redraws when the toggle changes there. */
  protected readonly needsPolicy = computed(() => this._state.lossDetailsValue().unknownPolicy);
  protected readonly component = computed(
    () => this._state.reserveValue().initialReserve.component,
  );
  protected readonly labels = FnolLabels;
  protected readonly components = ReserveComponentTypes;
  protected readonly componentLabels = ReserveComponentLabels;
  protected readonly fieldError = fieldError;

  /** The amount as the user types, for the authority indicator. */
  protected readonly amount = toSignal(this.form.controls.amount.valueChanges, {
    initialValue: this.form.controls.amount.value,
  });

  /** The amount's rules depend on the component, so it is checked again when that changes. */
  protected componentChanged(): void {
    this.form.controls.amount.updateValueAndValidity();
  }
}
