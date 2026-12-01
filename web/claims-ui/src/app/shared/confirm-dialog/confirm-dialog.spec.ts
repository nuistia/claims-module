import { TestBed } from '@angular/core/testing';
import { MAT_DIALOG_DATA, MatDialogRef } from '@angular/material/dialog';
import { ConfirmDialog, ConfirmDialogData } from './confirm-dialog';

describe('ConfirmDialog', () => {
  const close = vi.fn();

  let fixtureRef: { whenStable(): Promise<unknown> };

  async function render(data: ConfirmDialogData): Promise<HTMLElement> {
    close.mockClear();
    TestBed.configureTestingModule({
      providers: [
        { provide: MAT_DIALOG_DATA, useValue: data },
        { provide: MatDialogRef, useValue: { close } },
      ],
    });
    const fixture = TestBed.createComponent(ConfirmDialog);
    fixtureRef = fixture;
    await fixture.whenStable();
    return fixture.nativeElement as HTMLElement;
  }

  function confirmButton(element: HTMLElement): HTMLButtonElement {
    return [...element.querySelectorAll('button')].find((b) => b.textContent?.includes('Go'))!;
  }

  it('shows the message and the details list', async () => {
    const element = await render({
      title: 'Create claim?',
      message: 'The claim has warnings.',
      details: ['No risk object was added.'],
      confirmLabel: 'Go',
    });

    expect(element.textContent).toContain('The claim has warnings.');
    expect(element.querySelector('li')?.textContent).toBe('No risk object was added.');
  });

  it('closes with no reason when none is asked', async () => {
    const element = await render({ title: 't', message: 'm', confirmLabel: 'Go' });

    confirmButton(element).click();

    expect(close).toHaveBeenCalledWith({ reason: null });
  });

  it('waits for a required reason, then returns it trimmed', async () => {
    const element = await render({
      title: 'Reopen claim',
      message: 'm',
      confirmLabel: 'Go',
      reason: { label: 'Reopen reason', required: true, maxLength: 500 },
    });
    expect(confirmButton(element).disabled).toBe(true);

    const textarea = element.querySelector('textarea')!;
    textarea.value = '  New evidence  ';
    textarea.dispatchEvent(new Event('input'));
    await fixtureRef.whenStable();
    confirmButton(element).click();

    expect(close).toHaveBeenCalledWith({ reason: 'New evidence' });
  });
});
