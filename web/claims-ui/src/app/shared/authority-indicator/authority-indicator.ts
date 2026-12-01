import { Component, LOCALE_ID, computed, inject, input } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { ReferenceDataService } from '../../api/reference-data.service';
import { AuthorityIndicatorLabels } from '../../core/constants/display-labels';
import { WholeMoneyDigits } from '../../core/constants/money';
import { formatMoney } from '../pipes/money.pipe';
import { requiredAuthorityFor } from './reserve-authority';

/** Placeholder for the limit in AuthorityIndicatorLabels. */
const LimitPlaceholder = '{limit}';

/**
 * The real-time authority threshold indicator (spec s.11.2 step 3, s.11.3 tab 3): who must approve
 * a reserve of the typed amount. The limits come from the API (`GET /api/reference/reserve-authority`),
 * so the screen and the server can't disagree. Shows nothing until there is an amount and the limits.
 */
@Component({
  selector: 'app-authority-indicator',
  templateUrl: './authority-indicator.html',
  styleUrl: './authority-indicator.scss',
  // A live region, so a screen reader hears the change while the user types.
  host: { 'aria-live': 'polite' },
})
export class AuthorityIndicator {
  /** The amount being typed; empty hides the indicator. */
  readonly amount = input<number | null | undefined>(null);

  private readonly _locale = inject(LOCALE_ID);
  private readonly _limits = toSignal(inject(ReferenceDataService).reserveAuthority(), {
    initialValue: null,
  });

  protected readonly authority = computed(() => {
    const amount = this.amount();
    const limits = this._limits();
    return amount === null || amount === undefined || !Number.isFinite(amount) || !limits
      ? null
      : requiredAuthorityFor(amount, limits);
  });

  protected readonly label = computed(() => {
    const authority = this.authority();
    const limits = this._limits();
    if (!authority || !limits) {
      return '';
    }

    const limit = formatMoney(
      limits.autoApprovalLimit,
      this._locale,
      limits.currency,
      WholeMoneyDigits,
    );
    return AuthorityIndicatorLabels[authority].replace(LimitPlaceholder, limit);
  });
}
