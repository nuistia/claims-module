import {
  ClaimSeverity,
  ClaimStatus,
  ValidationIssueStatus,
  ValidationSeverity,
} from '../../api/models';

/** The five tabs of the claim detail (spec s.11.3), in order; the URL names them (`?tab=parties`). */
export const ClaimDetailTabs = ['overview', 'parties', 'reserves', 'documents', 'audit'] as const;
export type ClaimDetailTab = (typeof ClaimDetailTabs)[number];

/** The query parameter that holds the open tab. */
export const ClaimDetailTabParam = 'tab';

/** The tab shown when the URL names none (it is left out of the URL). */
export const DefaultClaimDetailTab: ClaimDetailTab = 'overview';

export const ClaimDetailTabLabels: Readonly<Record<ClaimDetailTab, string>> = {
  overview: 'Overview',
  parties: 'Parties',
  reserves: 'Reserves',
  documents: 'Documents',
  audit: 'Audit Log',
};

/** Field limits of the claim's edits. They mirror the API's (Claim, ClaimValidationIssue). */
export const ClaimDetailLimits = {
  /** Claim notes (decisions.md B13). */
  notesMaxLength: 4000,
  /** The closure, withdrawal and reopen reason (Claim.ClosureReasonMaxLength). */
  statusReasonMaxLength: 500,
  /** A waived Critical issue's reason (ClaimValidationIssue.MessageMaxLength). */
  waiveReasonMaxLength: 500,
} as const;

/** The notes field's visible height, in text rows. */
export const NotesTextareaRows = 5;

/** The statuses in which a claim can't be edited (decisions.md B14); a status change still works. */
export const LockedStatuses: readonly ClaimStatus[] = ['Closed', 'Withdrawn'];

/** The menu text of each move (spec s.4.2). Reopened stands for the whole reopen, straight to Open. */
export const StatusActionLabels: Readonly<Record<ClaimStatus, string>> = {
  Draft: 'Back to Draft',
  Open: 'Open',
  UnderInvestigation: 'Start investigation',
  PendingPayment: 'Move to pending payment',
  Closed: 'Close claim',
  Reopened: 'Reopen',
  Withdrawn: 'Withdraw',
};

/** The reason field of a move, where the move has one (spec s.4.2, decisions.md B16). */
export const StatusReasonLabels: Partial<Record<ClaimStatus, string>> = {
  Closed: 'Closure note',
  Withdrawn: 'Withdrawal reason',
  Reopened: 'Reopen reason',
};

export const ClaimSeverityLabels: Readonly<Record<ClaimSeverity, string>> = {
  Minor: 'Minor',
  Standard: 'Standard',
  Critical: 'Critical',
  Catastrophic: 'Catastrophic',
};

export const ValidationSeverityLabels: Readonly<Record<ValidationSeverity, string>> = {
  Warning: 'Warning',
  Critical: 'Critical',
};

export const ValidationIssueStatusLabels: Readonly<Record<ValidationIssueStatus, string>> = {
  Open: 'Open',
  Acknowledged: 'Acknowledged',
  Resolved: 'Resolved',
  Waived: 'Waived',
};

/** The closing pre-flight checklist (spec s.4.3, CC-01 to CC-04). */
export const ClosingCheckLabels = {
  noPendingReserves: 'No reserve transactions are waiting for approval',
  pendingReserves: 'Reserve transactions are waiting for approval',
  noOpenCriticalIssues: 'No open Critical validation issues',
  openCriticalIssues: 'Open Critical validation issues remain',
  hasClaimant: 'At least one active Claimant',
  noClaimant: 'No active Claimant',
  noOpenReserves: 'No reserve holds a balance',
  openReserves: 'Reserves still hold a balance',
} as const;

/** Texts of the claim detail screen. */
export const ClaimDetailLabels = {
  back: 'Back to claims',
  copy: 'Copy claim number',
  copied: 'Claim number copied.',
  notFound: 'Claim not found',
  notFoundMessage: 'There is no claim with this id, or you cannot see it.',
  noPolicy: 'No policy linked',
  unassigned: 'Unassigned',
  policy: 'Policy',
  client: 'Client',
  lossDate: 'Loss date',
  causeOfLoss: 'Cause of loss',
  handler: 'Assigned handler',
  changeStatus: 'Change status',
  noNextStatus: 'No further status changes',
  roleRequired: 'or above',
  locked: 'Claim is locked: Closed and Withdrawn claims cannot be edited.',
  comingNext: 'This tab is built in the next step.',
  // Status change dialog
  statusTitle: 'Change status',
  statusConfirm: 'Change status',
  closingChecklist: 'Before closing',
  closingBlocked: 'Resolve the items marked ✗ before closing.',
  reopenNote: 'A reopened claim moves straight to Open.',
  reopened: 'Claim reopened.',
  confirmOpenReserves: 'I confirm closing the claim with open reserves.',
  openReservesJustification: 'Justification for open reserves',
  reasonRequired: 'A reason is required.',
  cancel: 'Cancel',
  // Overview
  lossEvent: 'Loss event',
  description: 'Description',
  location: 'Location',
  severity: 'Severity',
  estimatedLoss: 'Estimated loss',
  notes: 'Claim notes',
  saveNotes: 'Save notes',
  notesSaved: 'Notes saved.',
  issues: 'Validation issues',
  noIssues: 'No validation issues.',
  rerunChecks: 'Re-run checks',
  checksDone: 'Checks run again.',
  acknowledge: 'Acknowledge',
  acknowledged: 'Warning acknowledged.',
  waive: 'Waive',
  waiveTitle: 'Waive Critical issue',
  waiveMessage:
    'The issue no longer blocks opening the claim. The reason is kept in the audit log.',
  waiveReason: 'Waive reason',
  waived: 'Issue waived.',
  linkPolicy: 'Link policy',
  linkPolicyHint: 'Reserves need a linked policy.',
  linkPolicySearch: 'Policy number or client name',
  noPolicyMatches: 'No matching policies.',
  pickPolicy: 'Select a policy from the list.',
  policyLinked: 'Policy linked.',
  // Parties
  parties: 'Parties',
  addParty: 'Add party',
  save: 'Save',
  partyAdded: 'Party added.',
  role: 'Role',
  name: 'Name',
  contact: 'Contact',
  status: 'Status',
  active: 'Active',
  inactive: 'Inactive',
  remove: 'Remove',
  removeTitle: 'Remove party',
  removeConfirm: 'Remove',
  partyRemoved: 'Party removed.',
  lastClaimant: 'The last active Claimant cannot be removed.',
  noParties: 'No parties yet.',
} as const;

/** The table columns of the Parties tab. */
export const PartyColumns = ['role', 'name', 'contact', 'status', 'actions'] as const;

/** "Change status to Closed?" */
export function statusChangeTitle(target: string): string {
  return `Change status to ${target}?`;
}

/** "CLM-2025-0000042 moves from Open to Closed." */
export function statusChangeMessage(claimNumber: string, from: string, to: string): string {
  return `${claimNumber} moves from ${from} to ${to}.`;
}

/** "Status changed to Closed." */
export function statusChangedMessage(status: string): string {
  return `Status changed to ${status}.`;
}

/** "Supervisor or above" next to a move the user's role can't make. */
export function roleRequiredLabel(role: string): string {
  return `${role} ${ClaimDetailLabels.roleRequired}`;
}

/** "Remove Ann Lee (Claimant) from the claim? The party stays listed as inactive." */
export function removePartyMessage(name: string, role: string): string {
  return `Remove ${name} (${role}) from the claim? The party stays listed as inactive.`;
}
