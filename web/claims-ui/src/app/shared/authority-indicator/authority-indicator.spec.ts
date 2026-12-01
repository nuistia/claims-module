import { TestBed } from '@angular/core/testing';
import { of } from 'rxjs';
import { ReserveAuthorityLimits } from '../../api/models';
import { ReferenceDataService } from '../../api/reference-data.service';
import { AuthorityIndicator } from './authority-indicator';
import { requiredAuthorityFor } from './reserve-authority';

const SpecLimits: ReserveAuthorityLimits = {
  autoApprovalLimit: 10_000,
  supervisorLimit: 100_000,
  claimTotalLimit: 10_000_000,
  currency: 'USD',
};

describe('requiredAuthorityFor', () => {
  // Spec s.6.3 tiers with boundary values; the absolute amount counts (decreases too).
  it.each([
    [0, 'None'],
    [10_000, 'None'],
    [10_000.01, 'Supervisor'],
    [100_000, 'Supervisor'],
    [100_000.01, 'Manager'],
    [-10_000, 'None'],
    [-10_000.01, 'Supervisor'],
    [-100_000.01, 'Manager'],
  ] as const)('%d needs %s', (amount, expected) => {
    expect(requiredAuthorityFor(amount, SpecLimits)).toBe(expected);
  });
});

describe('AuthorityIndicator', () => {
  async function render(amount: number | null): Promise<string> {
    TestBed.configureTestingModule({
      providers: [
        { provide: ReferenceDataService, useValue: { reserveAuthority: () => of(SpecLimits) } },
      ],
    });
    const fixture = TestBed.createComponent(AuthorityIndicator);
    fixture.componentRef.setInput('amount', amount);
    await fixture.whenStable();
    return (fixture.nativeElement as HTMLElement).textContent?.trim() ?? '';
  }

  // Spec s.11.2 step 3: the three texts.
  it.each([
    [10_000, '✓ Auto-approved (≤ $10,000)'],
    [50_000, '⚠ Supervisor approval required'],
    [250_000, '⚠ Manager approval required'],
  ])('shows the text for %d', async (amount, text) => {
    expect(await render(amount)).toBe(text);
  });

  it('shows nothing without an amount', async () => {
    expect(await render(null)).toBe('');
  });
});
