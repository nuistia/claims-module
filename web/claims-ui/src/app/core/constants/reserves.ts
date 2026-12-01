import {
  ApprovalStatus,
  PostingStatus,
  RequiredAuthority,
  ReserveTransactionType,
} from '../../api/models';

/** Field limits of the reserve forms. They mirror the API's (ReserveTransaction). */
export const ReserveLimits = {
  changeReasonMaxLength: 500,
  rejectionReasonMaxLength: 500,
} as const;

/**
 * Amounts must stay below this size: money is DECIMAL(19,4), so 15 digits before the decimal point
 * (the API's ReserveRules.RequiredAmount).
 */
export const MaxReserveAmountExclusive = 1e15;

/** The transaction history's columns, in order (spec s.11.3 tab 3), then the row actions. */
export const ReserveHistoryColumns = [
  'date',
  'type',
  'component',
  'amount',
  'status',
  'submittedBy',
  'approvedBy',
  'posting',
  'actions',
] as const;

/** The Add Reserve panel's width (a CSS length, as MatDialog takes it). */
export const ReservePanelWidth = '440px';

/** The transaction types of the Add Reserve panel (decisions.md F6). */
export const ReserveTransactionTypeLabels: Readonly<Record<ReserveTransactionType, string>> = {
  Add: 'Add',
  Adjust: 'Adjust',
  Reverse: 'Reverse',
};

/** What each type does, under the type field. */
export const ReserveTransactionTypeHints: Readonly<Record<ReserveTransactionType, string>> = {
  Add: 'Raises the balance by the amount.',
  Adjust: 'Changes the balance by the amount; a negative amount lowers it.',
  Reverse: 'Brings the whole balance back to zero.',
};

export const ApprovalStatusLabels: Readonly<Record<ApprovalStatus, string>> = {
  AutoApproved: 'Auto-approved',
  PendingApproval: 'Pending approval',
  Approved: 'Approved',
  Rejected: 'Rejected',
  Cancelled: 'Retracted',
};

/** The GL posting badge (spec s.11.3: Pending | Posted | Failed). */
export const PostingStatusLabels: Readonly<Record<PostingStatus, string>> = {
  NotApplicable: '—',
  Pending: 'Pending',
  Posted: 'Posted',
  Failed: 'Failed',
  Cancelled: 'Cancelled',
};

/** The role needed to approve, in the disabled Approve button's hint. */
export const ApproverRoleLabels: Readonly<Record<RequiredAuthority, string>> = {
  None: '',
  Supervisor: 'Supervisor',
  Manager: 'Manager',
};

/** Texts of the Reserves tab and the Add Reserve panel. */
export const ReserveLabels = {
  title: 'Reserves',
  total: 'Total reserves',
  currentBalance: 'Current balance',
  pending: 'Pending',
  history: 'Transaction history',
  noTransactions: 'No reserve transactions yet.',
  addReserve: 'Add reserve',
  noPolicy: 'Link a policy before adding reserves.',
  date: 'Date',
  type: 'Type',
  component: 'Component',
  amount: 'Amount',
  status: 'Status',
  submittedBy: 'Submitted by',
  approvedBy: 'Approved by',
  posting: 'GL posting',
  approve: 'Approve',
  approved: 'Reserve approved.',
  reject: 'Reject',
  rejectTitle: 'Reject reserve',
  rejectReason: 'Rejection reason',
  rejected: 'Reserve rejected.',
  retract: 'Retract',
  retractTitle: 'Retract reserve',
  retractMessage: 'The pending transaction is cancelled. It stays in the history as Retracted.',
  retracted: 'Reserve retracted.',
  retry: 'Retry',
  retryQueued: 'GL posting queued again.',
  ownSubmission: 'You cannot approve your own submission',
  cancel: 'Cancel',
  // Add Reserve panel
  panelTitle: 'Add reserve',
  transactionType: 'Type',
  reason: 'Reason',
  reverseAmount: 'Reverses the balance of',
  submit: 'Submit',
  submitted: 'Reserve submitted.',
  submittedForApproval: 'Reserve submitted for approval.',
  amountNotZero: 'The amount cannot be zero.',
  amountPositive: 'An Add must be above zero.',
  amountTooLarge: 'The amount can have at most 15 digits before the decimal point.',
  limitOverride: 'Claim limit override',
  limitOverrideOn: 'On: reserves may total more than the claim limit.',
  limitOverrideOff: 'Off: reserves cannot total more than the claim limit.',
  setOverride: 'Allow above limit',
  overrideTitle: 'Allow reserves above the claim limit',
  overrideMessage:
    'The claim can then hold more than the claim total limit in reserves. This cannot be turned off here.',
  overrideSet: 'Claim limit override set.',
} as const;

/** "Manager approval required" next to a disabled Approve button. */
export function approverRequiredLabel(role: string): string {
  return `${role} approval required`;
}

/** "Approve +$50,000.00 on Indemnity?" */
export function approveMessage(amount: string, component: string): string {
  return `Approve ${amount} on ${component}?`;
}

/** "Reject +$50,000.00 on Indemnity?" */
export function rejectMessage(amount: string, component: string): string {
  return `Reject ${amount} on ${component}?`;
}

/**
 * The claim total warning (spec s.8, ReserveAmount aggregate check; the API's
 * ReserveSubmission.ClaimLimitWarning), with the limit filled in.
 */
export function claimLimitWarning(limit: string): string {
  return `Total reserves will exceed ${limit}. Manager override required.`;
}
