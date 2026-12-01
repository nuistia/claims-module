import { DatePipe } from '@angular/common';
import { Component, inject, input, signal } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { MatPaginatorModule, PageEvent } from '@angular/material/paginator';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { RouterLink } from '@angular/router';
import { ClaimsService } from '../../../api/claims.service';
import { AuditEntry, ClaimDetail } from '../../../api/models';
import {
  AuditDefaultPageSize,
  AuditLabels,
  AuditPageSizeOptions,
} from '../../../core/constants/audit-log';
import { FirstPage } from '../../../core/constants/claims-list';
import {
  ClaimDetailTab,
  ClaimDetailTabParam,
  DefaultClaimDetailTab,
} from '../../../core/constants/claim-detail';
import { DisplayDateTimeFormat, EmptyValue } from '../../../core/constants/display-labels';
import { ButtonSpinnerDiameter } from '../../../core/constants/forms';
import { eventTypeLabel, relatedLink } from './audit-rules';

/**
 * Tab 5, Audit Log (spec s.11.3): every audit event of the claim, newest first, page by page. Each
 * entry shows its time, an event type badge, the description, the user and a link to the related
 * entity's tab. The log is append-only, so the tab has no edit or delete.
 */
@Component({
  selector: 'app-audit-tab',
  imports: [DatePipe, MatPaginatorModule, MatProgressSpinnerModule, RouterLink],
  templateUrl: './audit-tab.html',
  styleUrl: './audit-tab.scss',
})
export class AuditTab {
  readonly claim = input.required<ClaimDetail>();

  private readonly _claims = inject(ClaimsService);

  protected readonly labels = AuditLabels;
  protected readonly pageSizeOptions = AuditPageSizeOptions;
  protected readonly dateTimeFormat = DisplayDateTimeFormat;
  protected readonly spinnerDiameter = ButtonSpinnerDiameter;
  protected readonly eventTypeLabel = eventTypeLabel;
  protected readonly relatedLink = relatedLink;

  /** The page on screen; the API counts pages from 1, MatPaginator from 0. */
  protected readonly page = signal(FirstPage);
  protected readonly pageSize = signal(AuditDefaultPageSize);

  /** One page of the log; a new claim, page or page size loads it again. */
  protected readonly entries = rxResource({
    params: () => ({ id: this.claim().id, page: this.page(), pageSize: this.pageSize() }),
    stream: ({ params }) => this._claims.auditLog(params.id, params.page, params.pageSize),
  });

  protected changePage(event: PageEvent): void {
    this.page.set(event.pageIndex + FirstPage);
    this.pageSize.set(event.pageSize);
  }

  /** The query parameters of a tab's link; Overview is the default, so it leaves `tab` out. */
  protected tabParams(tab: ClaimDetailTab): Record<string, string | null> {
    return { [ClaimDetailTabParam]: tab === DefaultClaimDetailTab ? null : tab };
  }

  /** The user's name; "System" for an entry a background job wrote. */
  protected userName(entry: AuditEntry): string {
    return entry.createdByUserId ? (entry.createdByName ?? EmptyValue) : this.labels.system;
  }
}
