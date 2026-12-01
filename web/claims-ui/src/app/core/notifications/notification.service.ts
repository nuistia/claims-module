import { Injectable, inject } from '@angular/core';
import { MatSnackBar } from '@angular/material/snack-bar';
import {
  NotificationDismissLabel,
  NotificationDurationsMs,
  NotificationPanelClasses,
} from '../constants/notifications';

export type NotificationSeverity = keyof typeof NotificationDurationsMs;

/** Material snackbars with a severity (spec s.11.4); one place, so they all look alike. */
@Injectable({ providedIn: 'root' })
export class NotificationService {
  private readonly _snackBar = inject(MatSnackBar);

  success(message: string): void {
    this.show(message, 'success');
  }

  info(message: string): void {
    this.show(message, 'info');
  }

  warning(message: string): void {
    this.show(message, 'warning');
  }

  error(message: string): void {
    this.show(message, 'error');
  }

  show(message: string, severity: NotificationSeverity): void {
    this._snackBar.open(message, NotificationDismissLabel, {
      duration: NotificationDurationsMs[severity],
      panelClass: NotificationPanelClasses[severity],
      // Errors interrupt a screen reader; the rest wait for a pause.
      politeness: severity === 'error' ? 'assertive' : 'polite',
    });
  }
}
