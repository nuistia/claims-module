import { Component, computed, input } from '@angular/core';
import { ClaimStatus } from '../../api/models';
import { ClaimStatusLabels } from '../../core/constants/display-labels';

/**
 * A claim status chip in the spec's colours (spec s.11.1): Draft grey, Open blue,
 * UnderInvestigation orange, PendingPayment purple, Closed green, Reopened amber, Withdrawn dark
 * grey. The colours are the --status-* properties from styles/_status-colors.scss.
 */
@Component({
  selector: 'app-status-badge',
  templateUrl: './status-badge.html',
  styleUrl: './status-badge.scss',
  host: { '[class]': 'cssClass()' },
})
export class StatusBadge {
  readonly status = input.required<ClaimStatus>();

  protected readonly label = computed(() => ClaimStatusLabels[this.status()]);

  /** `UnderInvestigation` → `status-under-investigation`, matching the SCSS map's keys. */
  protected readonly cssClass = computed(
    () =>
      `status-badge status-${this.status()
        .replace(/([a-z])([A-Z])/g, '$1-$2')
        .toLowerCase()}`,
  );
}
