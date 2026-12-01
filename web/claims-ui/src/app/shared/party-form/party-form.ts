import { FormControl, FormGroup, ValidatorFn, Validators } from '@angular/forms';
import { ClaimParty, NewClaimParty, PartyRole, PartyType } from '../../api/models';
import { PartyLimits } from '../../core/constants/parties';

// The party form (spec s.9.3), shared by the FNOL form's step 2 and the claim's Parties tab. The
// control names match the API's fields in camelCase, so applyServerErrors finds `email` for
// `Email` (or `parties.0.email` for `Parties[0].Email` inside the FNOL form).

export type PartyForm = FormGroup<{
  role: FormControl<PartyRole | null>;
  type: FormControl<PartyType>;
  firstName: FormControl<string>;
  lastName: FormControl<string>;
  companyName: FormControl<string>;
  email: FormControl<string>;
  phone: FormControl<string>;
}>;

/** The fields that name a party, from a form value or the API's ClaimParty. */
export interface PartyNameParts {
  type?: PartyType | null;
  firstName?: string | null;
  lastName?: string | null;
  companyName?: string | null;
}

/** A name field is required only for the matching party type (spec s.9.3). */
function requiredForType(type: PartyType): ValidatorFn {
  return (control) =>
    control.parent?.get('type')?.value === type ? Validators.required(control) : null;
}

export function createPartyForm(): PartyForm {
  const party: PartyForm = new FormGroup({
    role: new FormControl<PartyRole | null>(null, Validators.required),
    type: new FormControl<PartyType>('Person', { nonNullable: true }),
    firstName: new FormControl('', {
      nonNullable: true,
      validators: [requiredForType('Person'), Validators.maxLength(PartyLimits.nameMaxLength)],
    }),
    lastName: new FormControl('', {
      nonNullable: true,
      validators: [requiredForType('Person'), Validators.maxLength(PartyLimits.nameMaxLength)],
    }),
    companyName: new FormControl('', {
      nonNullable: true,
      validators: [
        requiredForType('Company'),
        Validators.maxLength(PartyLimits.companyNameMaxLength),
      ],
    }),
    email: new FormControl('', {
      nonNullable: true,
      validators: [Validators.email, Validators.maxLength(PartyLimits.emailMaxLength)],
    }),
    phone: new FormControl('', {
      nonNullable: true,
      validators: Validators.maxLength(PartyLimits.phoneMaxLength),
    }),
  });

  // The name validators read the type through the parent, which a control doesn't have yet when
  // it is first validated; check them again now that the group exists.
  revalidateNames(party);
  return party;
}

/** Re-runs the name checks, which depend on the party type. */
export function revalidateNames(party: PartyForm): void {
  const { firstName, lastName, companyName } = party.controls;
  [firstName, lastName, companyName].forEach((control) => control.updateValueAndValidity());
}

/** A copy of a filled row, so the row can be reset for the next party. */
export function copyPartyForm(draft: PartyForm): PartyForm {
  const copy = createPartyForm();
  copy.setValue(draft.getRawValue());
  return copy;
}

/** The display name of a party: a person's full name or the company name. */
export function partyName(party: PartyNameParts): string {
  return party.type === 'Company'
    ? (party.companyName ?? '').trim()
    : `${party.firstName ?? ''} ${party.lastName ?? ''}`.trim();
}

/** The display name of a saved party (the API calls the type `partyType`). */
export function claimPartyName(party: ClaimParty): string {
  return partyName({ ...party, type: party.partyType });
}

/** "claims@meridian.test · +1 555 0100", or empty without contact details. */
export function contactLine(email: string | null | undefined, phone: string | null | undefined) {
  return [email, phone].filter((part) => !!part).join(' · ');
}

/** Trims a text field; an empty one is sent as null. */
export function optionalText(value: string | null | undefined): string | null {
  const trimmed = (value ?? '').trim();
  return trimmed.length > 0 ? trimmed : null;
}

/** The API body of a party: only the name fields of its type, empty texts as null. */
export function toNewParty(party: PartyForm): NewClaimParty {
  const value = party.getRawValue();
  const isCompany = value.type === 'Company';
  return {
    role: value.role!,
    type: value.type,
    firstName: isCompany ? null : optionalText(value.firstName),
    lastName: isCompany ? null : optionalText(value.lastName),
    companyName: isCompany ? optionalText(value.companyName) : null,
    email: optionalText(value.email),
    phone: optionalText(value.phone),
  };
}
