import { Component, inject } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatToolbarModule } from '@angular/material/toolbar';
import { MatTooltipModule } from '@angular/material/tooltip';
import { RouterLink, RouterOutlet } from '@angular/router';
import { UserMenu } from '../auth/user-menu';
import { AppPaths } from '../constants/app-paths';
import { ShellLabels } from '../constants/shell';
import { ThemeService } from '../theme/theme.service';

/** Page frame: a toolbar on top and the routed page below it. */
@Component({
  selector: 'app-shell',
  imports: [
    MatToolbarModule,
    MatButtonModule,
    MatIconModule,
    MatTooltipModule,
    RouterLink,
    RouterOutlet,
    UserMenu,
  ],
  templateUrl: './shell.html',
  styleUrl: './shell.scss',
})
export class Shell {
  protected readonly theme = inject(ThemeService);
  protected readonly claimsPath = `/${AppPaths.claims}`;
  protected readonly labels = ShellLabels;
}
