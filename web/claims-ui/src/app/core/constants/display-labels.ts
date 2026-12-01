import {
  AssetType,
  ClaimStatus,
  PartyRole,
  PartyType,
  RequiredAuthority,
  ReserveComponentType,
} from '../../api/models';

/** How each claim status reads on screen. */
export const ClaimStatusLabels: Readonly<Record<ClaimStatus, string>> = {
  Draft: 'Draft',
  Open: 'Open',
  UnderInvestigation: 'Under investigation',
  PendingPayment: 'Pending payment',
  Closed: 'Closed',
  Reopened: 'Reopened',
  Withdrawn: 'Withdrawn',
};

/** How each party role reads on screen (spec s.9.3). */
export const PartyRoleLabels: Readonly<Record<PartyRole, string>> = {
  Claimant: 'Claimant',
  Insured: 'Insured',
  ThirdParty: 'Third party',
  Witness: 'Witness',
  Attorney: 'Attorney',
};

export const PartyTypeLabels: Readonly<Record<PartyType, string>> = {
  Person: 'Person',
  Company: 'Company',
};

/** How each asset type reads on screen (spec s.5.2). */
export const AssetTypeLabels: Readonly<Record<AssetType, string>> = {
  Vehicle: 'Vehicle',
  Property: 'Property',
  Person: 'Person',
  Equipment: 'Equipment',
  Other: 'Other',
};

/** How each reserve component reads on screen (spec s.6.1). */
export const ReserveComponentLabels: Readonly<Record<ReserveComponentType, string>> = {
  Indemnity: 'Indemnity',
  Expense: 'Expense',
  ALAE: 'ALAE',
  SubrogationRecoverable: 'Subrogation recoverable',
};

/** The authority indicator texts (spec s.11.2 step 3). `{limit}` is the auto-approval limit. */
export const AuthorityIndicatorLabels: Readonly<Record<RequiredAuthority, string>> = {
  None: '✓ Auto-approved (≤ {limit})',
  Supervisor: '⚠ Supervisor approval required',
  Manager: '⚠ Manager approval required',
};

/** The SLA breached marker (decisions.md F7): the SLA job flags claims not updated for 48 hours. */
export const SlaMarkerLabels = {
  text: 'SLA breached',
  hint: 'Not updated for 48 hours',
} as const;

/** Placeholder for an empty value. */
export const EmptyValue = '—';

/** Angular date pipe format for dates in tables, for example "Jun 15, 2025". */
export const DisplayDateFormat = 'mediumDate';

/** Angular date pipe format for a date with its time, for example "Jun 15, 2025, 10:30 AM". */
export const DisplayDateTimeFormat = 'MMM d, y, h:mm a';
