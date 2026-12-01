import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { App } from './app';

describe('App', () => {
  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [App],
      providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()],
    }).compileComponents();
  });

  it('renders the shell toolbar', async () => {
    const fixture = TestBed.createComponent(App);
    await fixture.whenStable();
    const compiled = fixture.nativeElement as HTMLElement;
    expect(compiled.querySelector('.brand')?.textContent).toContain('Claims');
  });

  it('shows the signed-in user and role in the header (spec s.11.4)', async () => {
    const fixture = TestBed.createComponent(App);
    await fixture.whenStable();
    const userButton = (fixture.nativeElement as HTMLElement).querySelector('.user-button');
    expect(userButton?.textContent).toContain('Claims Handler');
    expect(userButton?.textContent).toContain('Handler');
  });
});
