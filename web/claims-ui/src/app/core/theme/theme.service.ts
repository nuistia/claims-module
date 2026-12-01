import { DOCUMENT } from '@angular/common';
import { Injectable, effect, inject, signal } from '@angular/core';
import { StorageKeys } from '../constants/storage-keys';

export type ThemeMode = 'light' | 'dark';

const DarkSchemeQuery = '(prefers-color-scheme: dark)';

/**
 * Light or dark theme. The first visit follows the operating system; a toggle is remembered.
 * The Material theme uses light-dark() colours, so setting the CSS `color-scheme` of <html>
 * is all a switch needs (see styles/_theme.scss).
 */
@Injectable({ providedIn: 'root' })
export class ThemeService {
  private readonly _document = inject(DOCUMENT);
  private readonly _mode = signal<ThemeMode>(this.initialMode());

  readonly mode = this._mode.asReadonly();

  constructor() {
    effect(() => {
      this._document.documentElement.style.colorScheme = this._mode();
    });
  }

  toggle(): void {
    const next: ThemeMode = this._mode() === 'dark' ? 'light' : 'dark';
    this._mode.set(next);
    this.storage()?.setItem(StorageKeys.theme, next);
  }

  private initialMode(): ThemeMode {
    const stored = this.storage()?.getItem(StorageKeys.theme);
    if (stored === 'light' || stored === 'dark') {
      return stored;
    }

    const prefersDark = this._document.defaultView?.matchMedia?.(DarkSchemeQuery).matches ?? false;
    return prefersDark ? 'dark' : 'light';
  }

  private storage(): Storage | undefined {
    return this._document.defaultView?.localStorage;
  }
}
