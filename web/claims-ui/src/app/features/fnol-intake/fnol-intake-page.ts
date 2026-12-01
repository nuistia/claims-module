import { HttpErrorResponse, HttpStatusCode } from '@angular/common/http';
import { Component, DestroyRef, computed, inject, signal, viewChild } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { NgTemplateOutlet } from '@angular/common';
import { MatButtonModule } from '@angular/material/button';
import { provideNativeDateAdapter } from '@angular/material/core';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { MatStepper, MatStepperModule } from '@angular/material/stepper';
import { Router } from '@angular/router';
import { EMPTY, finalize, map, of, switchMap } from 'rxjs';
import { ClaimsService } from '../../api/claims.service';
import { CreateClaimCommand, IntakeIssue, ProblemDetails } from '../../api/models';
import { AppPaths } from '../../core/constants/app-paths';
import { FnolLabels, FnolSteps, claimCreatedMessage } from '../../core/constants/fnol-intake';
import { ButtonSpinnerDiameter } from '../../core/constants/forms';
import { NotificationService } from '../../core/notifications/notification.service';
import { ConfirmDialogService } from '../../shared/confirm-dialog/confirm-dialog.service';
import { FnolIntakeState } from './fnol-intake-state';
import { InitialReserve } from './initial-reserve/initial-reserve';
import { LossDetailsStep } from './loss-details-step/loss-details-step';
import { PartiesStep } from './parties-step/parties-step';
import { ReviewSummary } from './review-summary/review-summary';

/**
 * The FNOL intake form (spec s.11.2): a linear three-step stepper, one FormGroup per step, and
 * Create Claim. Before creating, the no-save intake check (decisions.md F2) lists the issues the
 * claim would get; when there are any, a confirmation dialog shows them first.
 */
@Component({
  selector: 'app-fnol-intake-page',
  imports: [
    NgTemplateOutlet,
    MatButtonModule,
    MatProgressSpinnerModule,
    MatStepperModule,
    InitialReserve,
    LossDetailsStep,
    PartiesStep,
    ReviewSummary,
  ],
  // A new form state per visit; the date and time pickers work with plain JavaScript Dates.
  providers: [FnolIntakeState, provideNativeDateAdapter()],
  templateUrl: './fnol-intake-page.html',
  styleUrl: './fnol-intake-page.scss',
})
export class FnolIntakePage {
  protected readonly state = inject(FnolIntakeState);
  protected readonly labels = FnolLabels;
  protected readonly steps = FnolSteps;
  protected readonly spinnerDiameter = ButtonSpinnerDiameter;
  protected readonly creating = signal(false);

  /** Step 2 can't be left while an inline row is open (noOpenDraft). */
  protected readonly draftOpen = computed(() => {
    // Read the signal only to redraw when step 2 changes; the error itself is on the form.
    this.state.partiesAndRisksValue();
    return this.state.partiesAndRisks.hasError('draftOpen');
  });

  private readonly _claims = inject(ClaimsService);
  private readonly _confirm = inject(ConfirmDialogService);
  private readonly _notifications = inject(NotificationService);
  private readonly _router = inject(Router);
  private readonly _destroyRef = inject(DestroyRef);
  private readonly _stepper = viewChild.required(MatStepper);

  protected create(): void {
    if (this.creating() || !this.state.canCreate()) {
      return;
    }

    const command = this.state.command();
    this.state.clearStepMessages();
    this.creating.set(true);

    // Check, confirm when there are issues, then create. A cancelled dialog ends with EMPTY, and
    // finalize turns the loading state off on every path.
    this._claims
      .checkIntake(command)
      .pipe(
        switchMap((issues) => this.confirmIssues(issues)),
        switchMap((confirmed) => (confirmed ? this.createClaim(command) : EMPTY)),
        finalize(() => this.creating.set(false)),
        takeUntilDestroyed(this._destroyRef),
      )
      .subscribe({
        next: (claim) => {
          this._notifications.success(claimCreatedMessage(claim.claimNumber));
          void this._router.navigate(['/', AppPaths.claims, claim.id]);
        },
        // The error interceptor has shown the snackbar; a 422 also goes onto the fields.
        error: (error: unknown) => this.showErrors(error),
      });
  }

  /** Spec s.11.2: a confirmation dialog when the claim would get validation issues. */
  private confirmIssues(issues: IntakeIssue[]) {
    if (issues.length === 0) {
      return of(true);
    }

    return this._confirm
      .confirm({
        title: FnolLabels.warningsTitle,
        message: FnolLabels.warningsMessage,
        details: issues.map((issue) => `${issue.severity}: ${issue.message}`),
        confirmLabel: FnolLabels.warningsConfirm,
      })
      .pipe(map((result) => result !== undefined));
  }

  private createClaim(command: CreateClaimCommand) {
    return this._claims.create(command, this.state.idempotencyKey);
  }

  private showErrors(error: unknown): void {
    if (
      error instanceof HttpErrorResponse &&
      error.status === HttpStatusCode.UnprocessableEntity &&
      error.error
    ) {
      this._stepper().selectedIndex = this.state.showServerErrors(error.error as ProblemDetails);
    }
  }
}
