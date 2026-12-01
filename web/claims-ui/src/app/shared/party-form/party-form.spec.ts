import { ClaimParty } from '../../api/models';
import {
  claimPartyName,
  contactLine,
  createPartyForm,
  partyName,
  revalidateNames,
  toNewParty,
} from './party-form';

describe('party form (spec s.9.3)', () => {
  it('requires first and last name for a person', () => {
    const party = createPartyForm();
    party.patchValue({ role: 'Claimant', type: 'Person' });

    expect(party.controls.firstName.hasError('required')).toBe(true);
    expect(party.controls.companyName.valid).toBe(true);
  });

  it('requires the company name for a company', () => {
    const party = createPartyForm();
    party.patchValue({ role: 'Claimant', type: 'Company' });
    revalidateNames(party);

    expect(party.controls.companyName.hasError('required')).toBe(true);
    expect(party.controls.firstName.valid).toBe(true);
  });

  it('checks the email', () => {
    const party = createPartyForm();
    party.controls.email.setValue('not-an-email');

    expect(party.controls.email.hasError('email')).toBe(true);
  });

  it('sends only the name fields of the type, and empty texts as null', () => {
    const party = createPartyForm();
    party.setValue({
      role: 'Witness',
      type: 'Company',
      firstName: 'left over',
      lastName: '',
      companyName: ' Meridian ',
      email: '  ',
      phone: '+1 555 0100',
    });

    expect(toNewParty(party)).toEqual({
      role: 'Witness',
      type: 'Company',
      firstName: null,
      lastName: null,
      companyName: 'Meridian',
      email: null,
      phone: '+1 555 0100',
    });
  });
});

describe('party display', () => {
  it('names a person or a company', () => {
    expect(partyName({ type: 'Person', firstName: 'Ann', lastName: 'Lee' })).toBe('Ann Lee');
    expect(partyName({ type: 'Company', companyName: 'Meridian' })).toBe('Meridian');
  });

  it('names a saved party by its partyType', () => {
    const party = { partyType: 'Company', companyName: 'Meridian' } as ClaimParty;
    expect(claimPartyName(party)).toBe('Meridian');
  });

  it('joins the contact details that exist', () => {
    expect(contactLine('a@b.test', '+1 555')).toBe('a@b.test · +1 555');
    expect(contactLine(null, '+1 555')).toBe('+1 555');
    expect(contactLine(null, null)).toBe('');
  });
});
