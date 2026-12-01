import { DOCUMENT } from '@angular/common';
import { TestBed } from '@angular/core/testing';
import { StorageKeys } from '../constants/storage-keys';
import { ThemeService } from './theme.service';

describe('ThemeService', () => {
  afterEach(() => vi.unstubAllGlobals());

  beforeEach(() => {
    localStorage.clear();
    document.documentElement.style.colorScheme = '';
  });

  // jsdom has no matchMedia, so each test that needs it provides one.
  function stubSystemPreference(prefersDark: boolean): void {
    vi.stubGlobal('matchMedia', () => ({ matches: prefersDark }) as MediaQueryList);
  }

  function create(): ThemeService {
    const service = TestBed.inject(ThemeService);
    TestBed.tick(); // runs the effect that writes color-scheme
    return service;
  }

  it('uses a remembered choice', () => {
    localStorage.setItem(StorageKeys.theme, 'dark');
    const service = create();
    expect(service.mode()).toBe('dark');
    expect(TestBed.inject(DOCUMENT).documentElement.style.colorScheme).toBe('dark');
  });

  it('falls back to the system preference when nothing is stored', () => {
    stubSystemPreference(true);
    expect(create().mode()).toBe('dark');
  });

  it('ignores an unknown stored value', () => {
    localStorage.setItem(StorageKeys.theme, 'purple');
    stubSystemPreference(false);
    expect(create().mode()).toBe('light');
  });

  it('toggles, applies and remembers the theme', () => {
    localStorage.setItem(StorageKeys.theme, 'light');
    const service = create();

    service.toggle();
    TestBed.tick();

    expect(service.mode()).toBe('dark');
    expect(document.documentElement.style.colorScheme).toBe('dark');
    expect(localStorage.getItem(StorageKeys.theme)).toBe('dark');
  });
});
