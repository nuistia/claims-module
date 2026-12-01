import { TestBed } from '@angular/core/testing';
import { of } from 'rxjs';
import { ClaimsService } from '../../../../api/claims.service';
import { ClaimDetail } from '../../../../api/models';
import { ClaimDetailLabels } from '../../../../core/constants/claim-detail';
import { NotificationService } from '../../../../core/notifications/notification.service';
import { claimDetail, fakeState } from '../../testing';
import { ClaimNotes } from './claim-notes';

describe('ClaimNotes', () => {
  let saved: (string | null)[];

  async function render(claim: ClaimDetail, locked = false) {
    saved = [];
    const { state, provider } = fakeState(locked);
    TestBed.configureTestingModule({
      providers: [
        provider,
        {
          provide: ClaimsService,
          useValue: {
            updateNotes: (_: string, notes: string | null) => {
              saved.push(notes);
              return of(undefined);
            },
          },
        },
        { provide: NotificationService, useValue: { success: vi.fn() } },
      ],
    });
    const fixture = TestBed.createComponent(ClaimNotes);
    fixture.componentRef.setInput('claim', claim);
    await fixture.whenStable();
    const element = fixture.nativeElement as HTMLElement;
    const textarea = element.querySelector('textarea')!;
    const saveButton = () =>
      [...element.querySelectorAll('button')].find((b) =>
        b.textContent?.includes(ClaimDetailLabels.saveNotes),
      )!;
    const type = async (value: string) => {
      textarea.value = value;
      textarea.dispatchEvent(new Event('input'));
      await fixture.whenStable();
    };
    return { fixture, state, textarea, saveButton, type };
  }

  it('shows the saved notes and offers Save only after a change', async () => {
    const { textarea, saveButton, type } = await render(
      claimDetail({ notes: 'Called the insured.' }),
    );
    expect(textarea.value).toBe('Called the insured.');
    expect(saveButton().disabled).toBe(true);

    await type('Called the insured. Awaiting photos.');
    expect(saveButton().disabled).toBe(false);
  });

  it('saves the trimmed text, then reloads', async () => {
    const { saveButton, type, state } = await render(claimDetail());

    await type('  Awaiting photos.  ');
    saveButton().click();

    expect(saved).toEqual(['Awaiting photos.']);
    expect(state.reload).toHaveBeenCalled();
  });

  it('sends null when the notes are cleared', async () => {
    const { saveButton, type } = await render(claimDetail({ notes: 'Old note' }));

    await type('   ');
    saveButton().click();

    expect(saved).toEqual([null]);
  });

  it('accepts 4000 characters and refuses 4001 (B13 boundary)', async () => {
    const { saveButton, type } = await render(claimDetail());

    await type('a'.repeat(4000));
    expect(saveButton().disabled).toBe(false);

    await type('a'.repeat(4001));
    expect(saveButton().disabled).toBe(true);
  });

  it('is read-only on a locked claim (B14)', async () => {
    const { textarea, saveButton } = await render(claimDetail({ status: 'Closed' }), true);

    expect(textarea.disabled).toBe(true);
    expect(saveButton().disabled).toBe(true);
  });
});
