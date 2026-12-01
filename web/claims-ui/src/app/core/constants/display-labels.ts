import { ClaimStatus, RequiredAuthority } from '../../api/models';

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

/** The authority indicator texts (spec s.11.2 step 3). `{limit}` is the auto-approval limit. */
export const AuthorityIndicatorLabels: Readonly<Record<RequiredAuthority, string>> = {
  None: '✓ Auto-approved (≤ {limit})',
  Supervisor: '⚠ Supervisor approval required',
  Manager: '⚠ Manager approval required',
};

/** Placeholder for an empty value. */
export const EmptyValue = '—';

/** Angular date pipe format for dates in tables, for example "Jun 15, 2025". */
export const DisplayDateFormat = 'mediumDate';
