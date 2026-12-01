import { DatePipe } from '@angular/common';
import { Component, DestroyRef, inject, input, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { EMPTY, Observable, catchError, finalize, switchMap } from 'rxjs';
import { ClaimsService } from '../../../../api/claims.service';
import { ClaimDetail, Guid, ValidationIssue } from '../../../../api/models';
import {
  ClaimDetailLabels,
  ClaimDetailLimits,
  ValidationIssueStatusLabels,
  ValidationSeverityLabels,
} from '../../../../core/constants/claim-detail';
import { DisplayDateTimeFormat } from '../../../../core/constants/display-labels';
import { ButtonSpinnerDiameter } from '../../../../core/constants/forms';
import { NotificationService } from '../../../../core/notifications/notification.service';
import { ConfirmDialogService } from '../../../../shared/confirm-dialog/confirm-dialog.service';
import { ClaimDetailState } from '../../claim-detail-state';

/**
 * The claim's validation issues (decisions.md F5, beyond spec s.11.3). An open Warning can be
 * acknowledged (BR-C-02); an open Critical issue can be waived with a reason (spec s.4.2 "or all
 * waived"). Re-run checks calls the validate endpoint (spec s.5.4).
 */
@Component({
  selector: 'app-validation-issues',
  imports: [DatePipe, MatButtonModule, MatProgressSpinnerModule],
  templateUrl: './validation-issues.html',
  styleUrl: './validation-issues.scss',
})
export class ValidationIssues {
  readonly claim = input.required<ClaimDetail>();

  private readonly _state = inject(ClaimDetailState);
  private readonly _claims = inject(ClaimsService);
  private readonly _confirm = inject(ConfirmDialogService);
  private readonly _notifications = inject(NotificationService);
  private readonly _destroyRef = inject(DestroyRef);

  protected readonly locked = this._state.locked;
  protected readonly labels = ClaimDetailLabels;
  protected readonly severityLabels = ValidationSeverityLabels;
  protected readonly statusLabels = ValidationIssueStatusLabels;
  protected readonly dateTimeFormat = DisplayDateTimeFormat;
  protected readonly spinnerDiameter = ButtonSpinnerDiameter;

  /** The issue (or 'checks') whose request is running; its button shows the loading state. */
  protected readonly busy = signal<Guid | 'checks' | null>(null);

  protected rerunChecks(): void {
    this.run('checks', this._claims.validate(this.claim().id), this.labels.checksDone);
  }

  protected acknowledge(issue: ValidationIssue): void {
    this.run(
      issue.id,
      this._claims.acknowledgeIssue(this.claim().id, issue.id),
      this.labels.acknowledged,
    );
  }

  protected waive(issue: ValidationIssue): void {
    const waived$ = this._confirm
      .confirm({
        title: this.labels.waiveTitle,
        message: this.labels.waiveMessage,
        details: [issue.message],
        confirmLabel: this.labels.waive,
        reason: {
          label: this.labels.waiveReason,
          required: true,
          maxLength: ClaimDetailLimits.waiveReasonMaxLength,
        },
      })
      .pipe(
        switchMap((result) =>
          result?.reason
            ? this._claims.waiveIssue(this.claim().id, issue.id, result.reason)
            : EMPTY,
        ),
      );
    this.run(issue.id, waived$, this.labels.waived);
  }

  /** Runs one request with its loading state; on success it reloads the claim. */
  private run(key: Guid | 'checks', request$: Observable<unknown>, success: string): void {
    this.busy.set(key);
    request$
      .pipe(
        // The error interceptor has shown the snackbar.
        catchError(() => EMPTY),
        finalize(() => this.busy.set(null)),
        takeUntilDestroyed(this._destroyRef),
      )
      .subscribe(() => {
        this._notifications.success(success);
        this._state.reload();
      });
  }
}
