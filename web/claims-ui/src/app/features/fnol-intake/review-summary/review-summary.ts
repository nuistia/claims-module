import { DatePipe } from '@angular/common';
import { Component, computed, inject } from '@angular/core';
import { CauseOfLossCode, Policy } from '../../../api/models';
import {
  AssetTypeLabels,
  DisplayDateTimeFormat,
  EmptyValue,
  PartyRoleLabels,
  ReserveComponentLabels,
} from '../../../core/constants/display-labels';
import { FnolLabels } from '../../../core/constants/fnol-intake';
import { MoneyPipe } from '../../../shared/pipes/money.pipe';
import { partyName } from '../../../shared/party-form/party-form';
import { lossDateTime } from '../fnol-intake-form';
import { FnolIntakeState } from '../fnol-intake-state';

/** Step 3's read-only review of everything entered (spec s.11.2), before Create Claim. */
@Component({
  selector: 'app-review-summary',
  imports: [DatePipe, MoneyPipe],
  templateUrl: './review-summary.html',
  styleUrl: './review-summary.scss',
})
export class ReviewSummary {
  private readonly _state = inject(FnolIntakeState);

  protected readonly details = this._state.lossDetailsValue;
  protected readonly partiesAndRisks = this._state.partiesAndRisksValue;

  protected readonly labels = FnolLabels;
  protected readonly dateTimeFormat = DisplayDateTimeFormat;
  protected readonly emptyValue = EmptyValue;
  protected readonly partyRoleLabels = PartyRoleLabels;
  protected readonly assetTypeLabels = AssetTypeLabels;
  protected readonly componentLabels = ReserveComponentLabels;
  protected readonly partyName = partyName;

  protected readonly policy = computed<Policy | null>(() => {
    const { unknownPolicy, policy } = this.details();
    return !unknownPolicy && policy && typeof policy === 'object' ? policy : null;
  });

  protected readonly lossDate = computed(() =>
    lossDateTime(this.details().lossDate, this.details().lossTime),
  );

  protected readonly cause = computed<CauseOfLossCode | null>(() => {
    const cause = this.details().causeOfLossCode;
    return cause && typeof cause === 'object' ? cause : null;
  });

  /** The reserve only counts with a policy; with Unknown Policy on it is disabled and not sent. */
  protected readonly reserve = computed(() => {
    const { component, amount } = this._state.reserveValue().initialReserve;
    return !this.details().unknownPolicy && component && amount !== null
      ? { component, amount }
      : null;
  });

  protected text(value: string): string {
    return value.trim() || this.emptyValue;
  }
}
