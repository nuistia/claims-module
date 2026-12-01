import { FormControl, FormGroup } from '@angular/forms';
import { FieldErrorMessages } from '../../core/constants/forms';
import { fieldError, serverErrorMessages } from './field-error';
import { ServerErrorKey } from './server-errors';

describe('fieldError', () => {
  it('shows the API message first, then a given text, then the common text', () => {
    const control = new FormControl('');
    control.setErrors({ required: true });
    expect(fieldError(control)).toBe(FieldErrorMessages['required']);
    expect(fieldError(control, { required: 'Pick one.' })).toBe('Pick one.');

    control.setErrors({ required: true, [ServerErrorKey]: 'From the API.' });
    expect(fieldError(control)).toBe('From the API.');
  });

  it('is empty for a valid control or an unknown key', () => {
    const control = new FormControl('x');
    expect(fieldError(control)).toBe('');

    control.setErrors({ somethingElse: true });
    expect(fieldError(control)).toBe('');
  });
});

describe('serverErrorMessages', () => {
  it('collects the API messages of the group', () => {
    const group = new FormGroup({ a: new FormControl(''), b: new FormControl('') });
    group.controls.a.setErrors({ [ServerErrorKey]: 'Bad a.' });
    group.controls.b.setErrors({ required: true });

    expect(serverErrorMessages(group)).toEqual(['Bad a.']);
  });
});
