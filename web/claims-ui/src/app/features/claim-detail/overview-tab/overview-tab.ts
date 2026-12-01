import { DatePipe } from '@angular/common';
import { Component, inject, input } from '@angular/core';
import { ClaimDetail } from '../../../api/models';
import { ClaimDetailLabels, ClaimSeverityLabels } from '../../../core/constants/claim-detail';
import { DisplayDateTimeFormat, EmptyValue } from '../../../core/constants/display-labels';
import { MoneyPipe } from '../../../shared/pipes/money.pipe';
import { ClaimDetailState } from '../claim-detail-state';
import { ClaimNotes } from './claim-notes/claim-notes';
import { LinkPolicy } from './link-policy/link-policy';
import { ValidationIssues } from './validation-issues/validation-issues';

/**
 * Tab 1, Overview (spec s.11.3): the loss event, the severity badge, the estimated loss and the
 * editable claim notes. Beyond the spec (decisions.md F5): the validation issues with Acknowledge
 * and Waive, and Link policy while no policy is linked; without them a Draft claim can't be opened
 * from the UI.
 */
@Component({
  selector: 'app-overview-tab',
  imports: [DatePipe, MoneyPipe, ClaimNotes, LinkPolicy, ValidationIssues],
  templateUrl: './overview-tab.html',
  styleUrl: './overview-tab.scss',
})
export class OverviewTab {
  readonly claim = input.required<ClaimDetail>();

  protected readonly locked = inject(ClaimDetailState).locked;
  protected readonly labels = ClaimDetailLabels;
  protected readonly severityLabels = ClaimSeverityLabels;
  protected readonly dateTimeFormat = DisplayDateTimeFormat;
  protected readonly emptyValue = EmptyValue;
}
