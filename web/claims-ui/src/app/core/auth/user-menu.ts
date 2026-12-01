import { Component, inject } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatMenuModule } from '@angular/material/menu';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { NotificationService } from '../notifications/notification.service';
import { AuthService } from './auth.service';
import { MockUser } from './mock-users';

/** Diameter of the small spinner shown while signing in, in pixels. */
const SpinnerDiameter = 16;

/**
 * The signed-in user's name and role in the header, with the role switcher for testing
 * (spec s.11.4). Picking a user signs in as them through the API.
 */
@Component({
  selector: 'app-user-menu',
  imports: [MatButtonModule, MatIconModule, MatMenuModule, MatProgressSpinnerModule],
  templateUrl: './user-menu.html',
  styleUrl: './user-menu.scss',
})
export class UserMenu {
  protected readonly auth = inject(AuthService);
  private readonly _notifications = inject(NotificationService);
  protected readonly spinnerDiameter = SpinnerDiameter;

  protected switchTo(user: MockUser): void {
    if (user.userName === this.auth.user().userName) {
      return;
    }

    // A failed sign-in is already shown by the error interceptor.
    this.auth.switchUser(user.userName).subscribe({
      next: () => this._notifications.info(`Signed in as ${user.displayName} (${user.role}).`),
      error: () => undefined,
    });
  }
}
