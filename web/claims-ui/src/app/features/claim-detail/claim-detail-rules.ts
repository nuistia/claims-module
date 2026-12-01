import {
  ClaimDetail,
  ClaimParty,
  ClaimReserves,
  ClaimStatus,
  ClaimStatusInfo,
  UserRole,
} from '../../api/models';
import { roleCovers } from '../../core/auth/roles';
import {
  ClaimDetailTab,
  ClaimDetailTabs,
  ClosingCheckLabels,
  DefaultClaimDetailTab,
  LockedStatuses,
  StatusReasonLabels,
} from '../../core/constants/claim-detail';

// The claim detail's rules that don't need Angular, so they are easy to test. The API checks every
// one of them again; the screen uses them to show the user what will happen before they ask.

/** The tab the URL names, or the default for a missing or unknown name. */
export function tabFromParam(value: string | null): ClaimDetailTab {
  return ClaimDetailTabs.find((tab) => tab === value) ?? DefaultClaimDetailTab;
}

/** Closed and Withdrawn claims can't be edited (decisions.md B14). */
export function isLocked(status: ClaimStatus): boolean {
  return LockedStatuses.includes(status);
}

/** One entry of the Change status menu. */
export interface StatusOption {
  status: ClaimStatus;
  /** The lowest role that may make the move (ClaimStatusTransitions.RequiredRole). */
  requiredRole: UserRole;
  /** False when the user's role is too low: the entry is shown, but disabled. */
  allowed: boolean;
}

/** The valid next statuses of `current` (spec s.4.2), each marked with whether `role` may move. */
export function nextStatusOptions(
  statuses: readonly ClaimStatusInfo[],
  current: ClaimStatus,
  role: UserRole,
): StatusOption[] {
  const info = statuses.find((entry) => entry.status === current);
  return (info?.nextStatuses ?? []).map((next) => ({
    status: next.status,
    requiredRole: next.requiredRole,
    allowed: roleCovers(role, next.requiredRole),
  }));
}

/** Active parties with the Claimant role (CC-03, BR-C-03). */
export function activeClaimants(parties: readonly ClaimParty[]): ClaimParty[] {
  return parties.filter((party) => party.isActive && party.partyRole === 'Claimant');
}

/** Remove is offered for active parties, except the last active Claimant (spec s.10.1, s.11.3). */
export function canRemoveParty(party: ClaimParty, parties: readonly ClaimParty[]): boolean {
  if (!party.isActive) {
    return false;
  }

  return party.partyRole !== 'Claimant' || activeClaimants(parties).length > 1;
}

export type ClosingCheckId = 'pendingReserves' | 'criticalIssues' | 'claimant' | 'openReserves';

/** One line of the closing pre-flight checklist (spec s.4.3, s.11.3). */
export interface ClosingCheck {
  id: ClosingCheckId;
  passed: boolean;
  /** A failed blocking check stops the close; CC-04 only asks for a confirmation. */
  blocking: boolean;
  label: string;
}

/**
 * The closing conditions CC-01 to CC-04 (spec s.4.3), read from the claim and its reserves. A
 * balance counts as open only above zero, like the API's (decisions.md B16): a negative
 * subrogation recovery is not an open reserve.
 */
export function closingChecks(claim: ClaimDetail, reserves: ClaimReserves): ClosingCheck[] {
  const noPending = !reserves.transactions.some((t) => t.approvalStatus === 'PendingApproval');
  const noCritical = !claim.validationIssues.some(
    (issue) => issue.severity === 'Critical' && issue.status === 'Open',
  );
  const claimant = activeClaimants(claim.parties).length > 0;
  const noOpenReserves = !reserves.components.some((component) => component.currentAmount > 0);

  return [
    {
      id: 'pendingReserves',
      passed: noPending,
      blocking: true,
      label: noPending ? ClosingCheckLabels.noPendingReserves : ClosingCheckLabels.pendingReserves,
    },
    {
      id: 'criticalIssues',
      passed: noCritical,
      blocking: true,
      label: noCritical
        ? ClosingCheckLabels.noOpenCriticalIssues
        : ClosingCheckLabels.openCriticalIssues,
    },
    {
      id: 'claimant',
      passed: claimant,
      blocking: true,
      label: claimant ? ClosingCheckLabels.hasClaimant : ClosingCheckLabels.noClaimant,
    },
    {
      id: 'openReserves',
      passed: noOpenReserves,
      blocking: false,
      label: noOpenReserves ? ClosingCheckLabels.noOpenReserves : ClosingCheckLabels.openReserves,
    },
  ];
}

/** True when a blocking closing check failed, so the close can't be confirmed. */
export function closingBlocked(checks: readonly ClosingCheck[] | null): boolean {
  return (checks ?? []).some((check) => check.blocking && !check.passed);
}

/** True when the claim would close with open reserves (CC-04): a confirmation is needed. */
export function closesWithOpenReserves(checks: readonly ClosingCheck[] | null): boolean {
  return (checks ?? []).some((check) => check.id === 'openReserves' && !check.passed);
}

/** What the status dialog asks for: a reason field (its label) and whether it is required. */
export interface StatusReasonRule {
  label: string | null;
  required: boolean;
}

/**
 * Withdraw and Reopen need a reason (spec s.4.2); closing with open reserves needs a justification
 * (CC-04); closing otherwise takes an optional note; other moves ask for nothing (decisions.md B16).
 */
export function statusReasonRule(
  target: ClaimStatus,
  checks: readonly ClosingCheck[] | null,
  justificationLabel: string,
): StatusReasonRule {
  if (target === 'Closed' && closesWithOpenReserves(checks)) {
    return { label: justificationLabel, required: true };
  }

  const label = StatusReasonLabels[target] ?? null;
  return { label, required: target === 'Withdrawn' || target === 'Reopened' };
}
