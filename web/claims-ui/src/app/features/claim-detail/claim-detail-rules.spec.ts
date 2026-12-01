import {
  ClaimDetail,
  ClaimParty,
  ClaimReserves,
  ClaimStatusInfo,
  ReserveComponentSummary,
  ReserveTransaction,
  ValidationIssue,
} from '../../api/models';
import { ClaimDetailLabels } from '../../core/constants/claim-detail';
import {
  canRemoveParty,
  closesWithOpenReserves,
  closingBlocked,
  closingChecks,
  isLocked,
  nextStatusOptions,
  statusReasonRule,
  tabFromParam,
} from './claim-detail-rules';

function party(id: string, role: ClaimParty['partyRole'], isActive = true): ClaimParty {
  return {
    id,
    partyRole: role,
    partyType: 'Person',
    firstName: id,
    lastName: null,
    companyName: null,
    contactEmail: null,
    contactPhone: null,
    notes: null,
    isActive,
  };
}

function issue(
  severity: ValidationIssue['severity'],
  status: ValidationIssue['status'],
): ValidationIssue {
  return {
    id: `${severity}-${status}`,
    code: 'X',
    severity,
    message: 'm',
    status,
    raisedAt: '2025-06-15T10:00:00Z',
    acknowledgedAt: null,
    resolvedAt: null,
    waivedAt: null,
    waiveReason: null,
  };
}

function claim(parties: ClaimParty[], issues: ValidationIssue[] = []): ClaimDetail {
  return { parties, validationIssues: issues } as ClaimDetail;
}

function reserves(balances: number[], approvals: ReserveTransaction['approvalStatus'][] = []) {
  return {
    components: balances.map((currentAmount) => ({ currentAmount }) as ReserveComponentSummary),
    transactions: approvals.map((approvalStatus) => ({ approvalStatus }) as ReserveTransaction),
  } as ClaimReserves;
}

function check(claimDetail: ClaimDetail, claimReserves: ClaimReserves, id: string) {
  return closingChecks(claimDetail, claimReserves).find((c) => c.id === id)!;
}

describe('claim detail rules', () => {
  describe('tabFromParam', () => {
    it('reads a known tab and falls back to Overview', () => {
      expect(tabFromParam('parties')).toBe('parties');
      expect(tabFromParam('audit')).toBe('audit');
      expect(tabFromParam(null)).toBe('overview');
      expect(tabFromParam('Parties')).toBe('overview');
      expect(tabFromParam('nonsense')).toBe('overview');
    });
  });

  describe('isLocked (decisions.md B14)', () => {
    it.each([
      ['Closed', true],
      ['Withdrawn', true],
      ['Open', false],
      ['Draft', false],
      ['Reopened', false],
    ] as const)('%s → %s', (status, expected) => {
      expect(isLocked(status)).toBe(expected);
    });
  });

  describe('nextStatusOptions (spec s.4.2)', () => {
    const statuses: ClaimStatusInfo[] = [
      { status: 'Closed', nextStatuses: [{ status: 'Reopened', requiredRole: 'Supervisor' }] },
      {
        status: 'Open',
        nextStatuses: [
          { status: 'UnderInvestigation', requiredRole: 'Handler' },
          { status: 'Closed', requiredRole: 'Handler' },
        ],
      },
      { status: 'Withdrawn', nextStatuses: [] },
    ];

    it('lists the valid next statuses for the current one', () => {
      expect(nextStatusOptions(statuses, 'Open', 'Handler').map((o) => o.status)).toEqual([
        'UnderInvestigation',
        'Closed',
      ]);
    });

    it('keeps a move the role cannot make, disabled (Reopen needs a Supervisor)', () => {
      expect(nextStatusOptions(statuses, 'Closed', 'Handler')).toEqual([
        { status: 'Reopened', requiredRole: 'Supervisor', allowed: false },
      ]);
      expect(nextStatusOptions(statuses, 'Closed', 'Supervisor')[0].allowed).toBe(true);
      expect(nextStatusOptions(statuses, 'Closed', 'Manager')[0].allowed).toBe(true);
    });

    it('is empty for a final status or an unknown list', () => {
      expect(nextStatusOptions(statuses, 'Withdrawn', 'Manager')).toEqual([]);
      expect(nextStatusOptions([], 'Open', 'Manager')).toEqual([]);
    });
  });

  describe('canRemoveParty (spec s.10.1)', () => {
    it('protects the last active Claimant', () => {
      const claimant = party('c1', 'Claimant');
      const parties = [claimant, party('w1', 'Witness'), party('c0', 'Claimant', false)];

      expect(canRemoveParty(claimant, parties)).toBe(false);
      expect(canRemoveParty(parties[1], parties)).toBe(true);
    });

    it('allows removing a Claimant while another active one remains', () => {
      const parties = [party('c1', 'Claimant'), party('c2', 'Claimant')];
      expect(canRemoveParty(parties[0], parties)).toBe(true);
    });

    it('offers nothing for an inactive party', () => {
      const inactive = party('w1', 'Witness', false);
      expect(canRemoveParty(inactive, [inactive])).toBe(false);
    });
  });

  describe('closingChecks (spec s.4.3)', () => {
    const withClaimant = claim([party('c1', 'Claimant')]);

    it('passes every check on a clean claim', () => {
      const checks = closingChecks(withClaimant, reserves([0], ['Approved', 'Rejected']));
      expect(checks.every((c) => c.passed)).toBe(true);
      expect(closingBlocked(checks)).toBe(false);
      expect(closesWithOpenReserves(checks)).toBe(false);
    });

    it('CC-01: blocks on a transaction waiting for approval', () => {
      const failed = check(withClaimant, reserves([0], ['PendingApproval']), 'pendingReserves');
      expect(failed).toMatchObject({ passed: false, blocking: true });
    });

    it('CC-02: blocks on an open Critical issue, not a waived one or a Warning', () => {
      const open = claim([party('c1', 'Claimant')], [issue('Critical', 'Open')]);
      const waived = claim(
        [party('c1', 'Claimant')],
        [issue('Critical', 'Waived'), issue('Warning', 'Open')],
      );

      expect(check(open, reserves([]), 'criticalIssues').passed).toBe(false);
      expect(check(waived, reserves([]), 'criticalIssues').passed).toBe(true);
    });

    it('CC-03: needs an active Claimant', () => {
      const inactive = claim([party('c1', 'Claimant', false), party('w1', 'Witness')]);
      expect(check(inactive, reserves([]), 'claimant').passed).toBe(false);
    });

    it.each([
      [0.01, false],
      [0, true],
      [-0.01, true],
    ])('CC-04: a balance of %s is open → passed %s (only above zero, B16)', (balance, passed) => {
      const result = check(withClaimant, reserves([balance]), 'openReserves');
      expect(result).toMatchObject({ passed, blocking: false });
    });

    it('CC-04 alone does not block, but asks for a confirmation', () => {
      const checks = closingChecks(withClaimant, reserves([100]));
      expect(closingBlocked(checks)).toBe(false);
      expect(closesWithOpenReserves(checks)).toBe(true);
    });
  });

  describe('statusReasonRule (spec s.4.2, decisions.md B16)', () => {
    const justification = ClaimDetailLabels.openReservesJustification;
    const openReserves = closingChecks(claim([party('c1', 'Claimant')]), reserves([100]));

    it('requires a reason to withdraw and to reopen', () => {
      expect(statusReasonRule('Withdrawn', null, justification).required).toBe(true);
      expect(statusReasonRule('Reopened', null, justification).required).toBe(true);
    });

    it('takes an optional note to close, a required justification with open reserves', () => {
      expect(statusReasonRule('Closed', [], justification)).toEqual({
        label: 'Closure note',
        required: false,
      });
      expect(statusReasonRule('Closed', openReserves, justification)).toEqual({
        label: justification,
        required: true,
      });
    });

    it('asks nothing for the other moves', () => {
      expect(statusReasonRule('UnderInvestigation', null, justification)).toEqual({
        label: null,
        required: false,
      });
    });
  });
});
