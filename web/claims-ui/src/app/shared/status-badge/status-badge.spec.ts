import { TestBed } from '@angular/core/testing';
import { ClaimStatus, ClaimStatuses } from '../../api/models';
import { StatusBadge } from './status-badge';

describe('StatusBadge', () => {
  async function render(status: ClaimStatus): Promise<HTMLElement> {
    const fixture = TestBed.createComponent(StatusBadge);
    fixture.componentRef.setInput('status', status);
    await fixture.whenStable();
    return fixture.nativeElement as HTMLElement;
  }

  // Spec s.11.1: each status has its own colour class, named like the SCSS map's keys.
  it.each([
    ['Draft', 'status-draft', 'Draft'],
    ['UnderInvestigation', 'status-under-investigation', 'Under investigation'],
    ['PendingPayment', 'status-pending-payment', 'Pending payment'],
    ['Withdrawn', 'status-withdrawn', 'Withdrawn'],
  ] as const)('%s gets class %s and label %s', async (status, cssClass, label) => {
    const element = await render(status);
    expect(element.classList).toContain(cssClass);
    expect(element.textContent?.trim()).toBe(label);
  });

  it('gives all seven statuses a different class', async () => {
    const classes = new Set<string>();
    for (const status of ClaimStatuses) {
      const element = await render(status);
      classes.add(
        [...element.classList].find((c) => c.startsWith('status-') && c !== 'status-badge')!,
      );
    }
    expect(classes.size).toBe(ClaimStatuses.length);
  });
});
