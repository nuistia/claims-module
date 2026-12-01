/**
 * Field limits of a party (spec s.9.3). They mirror the API's (ClaimParty, ContactInfo), so a form
 * stops the user before the API would answer with a 422.
 */
export const PartyLimits = {
  nameMaxLength: 100,
  companyNameMaxLength: 255,
  emailMaxLength: 255,
  phoneMaxLength: 50,
} as const;

/** Labels of the party fields, shared by the FNOL form and the claim's Parties tab. */
export const PartyFieldLabels = {
  role: 'Role',
  type: 'Type',
  firstName: 'First name',
  lastName: 'Last name',
  companyName: 'Company name',
  email: 'Email',
  phone: 'Phone',
} as const;
