import { FormArray, FormControl, FormGroup } from '@angular/forms';
import { ServerErrorKey, applyServerErrors, toControlPath } from './server-errors';

describe('toControlPath', () => {
  it.each([
    ['LossDate', 'lossDate'],
    ['Parties[0].Email', 'parties.0.email'],
    ['InitialReserve.Amount', 'initialReserve.amount'],
  ])('%s → %s', (field, path) => {
    expect(toControlPath(field)).toBe(path);
  });
});

describe('applyServerErrors', () => {
  function form(): FormGroup {
    return new FormGroup({
      lossDate: new FormControl(''),
      description: new FormControl(''),
      parties: new FormArray([new FormGroup({ email: new FormControl('') })]),
    });
  }

  it('puts each field message under its control and marks it touched (spec s.10.4)', () => {
    const group = form();

    const unmatched = applyServerErrors(group, {
      type: 'ValidationError',
      title: 'x',
      status: 422,
      errors: { LossDate: ['In the future.'], 'Parties[0].Email': ['Not an email.'] },
    });

    expect(unmatched).toEqual([]);
    expect(group.get('lossDate')?.getError(ServerErrorKey)).toBe('In the future.');
    expect(group.get('lossDate')?.touched).toBe(true);
    expect(group.get('parties.0.email')?.getError(ServerErrorKey)).toBe('Not an email.');
  });

  it('uses the field map for controls named differently', () => {
    const group = form();

    applyServerErrors(
      group,
      {
        type: 'ValidationError',
        title: 'x',
        status: 422,
        errors: { LossDescription: ['Too short.'] },
      },
      { LossDescription: 'description' },
    );

    expect(group.get('description')?.getError(ServerErrorKey)).toBe('Too short.');
  });

  it('returns the messages that match no control, for the top of the step', () => {
    const unmatched = applyServerErrors(form(), {
      type: 'ValidationError',
      title: 'x',
      status: 422,
      errors: { 'CLAIM.NO_CLAIMANT': ['At least one Claimant party is required.'] },
    });

    expect(unmatched).toEqual(['At least one Claimant party is required.']);
  });

  it('clears the server message once the user edits the field', () => {
    const group = form();
    applyServerErrors(group, {
      type: 'ValidationError',
      title: 'x',
      status: 422,
      errors: { LossDate: ['Bad.'] },
    });

    group.get('lossDate')?.setValue('2026-01-01');

    expect(group.get('lossDate')?.hasError(ServerErrorKey)).toBe(false);
  });
});
