import { signal } from '@angular/core';
import { ClaimDetail, ClaimParty, ReserveTransaction } from '../../api/models';
import { ClaimDetailState } from './claim-detail-state';

// Test helpers of the claim detail specs.

/** A ClaimDetailState stand-in: the tabs only read `locked` and call `reload`. */
export function fakeState(locked = false) {
  const state = { locked: signal(locked), reload: vi.fn() };
  return { state, provider: { provide: ClaimDetailState, useValue: state } };
}

export function party(id: string, role: ClaimParty['partyRole'], isActive = true): ClaimParty {
  return {
    id,
    partyRole: role,
    partyType: 'Person',
    firstName: id,
    lastName: 'Lee',
    companyName: null,
    contactEmail: `${id}@example.test`,
    contactPhone: null,
    notes: null,
    isActive,
  };
}

/** An Open claim with what the header and the tabs read. */
export function claimDetail(overrides: Partial<ClaimDetail> = {}): ClaimDetail {
  return {
    id: 'c1',
    claimNumber: 'CLM-2025-0000001',
    policyId: 'p1',
    policyNumber: 'POL-2024-001001',
    clientName: 'Meridian Transport LLC',
    status: 'Open',
    severity: 'Standard',
    reportedDate: '2025-06-15T10:00:00Z',
    assignedHandlerId: 'u1',
    assignedHandlerName: 'Hanna Handler',
    closedAt: null,
    closureReason: null,
    notes: null,
    reserveLimitOverride: false,
    lastUpdatedAt: '2025-06-15T10:00:00Z',
    isSlaBreached: false,
    lossEvent: {
      lossDate: '2025-06-14T09:30:00Z',
      lossDescription: 'Truck rear-ended at a red light.',
      lossLocation: null,
      causeOfLossCode: 'COL-VEH-COL',
      causeOfLossName: 'Vehicle Collision',
      estimatedLossAmount: null,
      estimatedLossCurrency: null,
      reportDate: '2025-06-15T10:00:00Z',
      policeReportNumber: null,
    },
    parties: [party('ann', 'Claimant')],
    riskObjects: [],
    validationIssues: [],
    totalReserves: 0,
    reserves: [],
    documents: [],
    recentAuditEntries: [],
    ...overrides,
  };
}

/** An auto-approved Add on Indemnity; tests override what they check. */
export function reserveTransaction(
  overrides: Partial<ReserveTransaction> = {},
): ReserveTransaction {
  return {
    id: 't1',
    reserveComponentId: 'r1',
    componentType: 'Indemnity',
    changeSequence: 1,
    transactionType: 'Add',
    amount: 5_000,
    currency: 'USD',
    previousBalance: 0,
    newBalance: 5_000,
    changeReason: 'Initial estimate',
    requiredAuthority: 'None',
    approvalStatus: 'AutoApproved',
    submittedByUserId: 'u1',
    submittedByName: 'Claims Handler',
    submittedAt: '2025-06-15T10:00:00Z',
    approvedByUserId: null,
    approvedByName: null,
    approvedAt: null,
    rejectedByUserId: null,
    rejectedByName: null,
    rejectedAt: null,
    rejectionReason: null,
    cancelledAt: null,
    postingStatus: 'Posted',
    postedAt: '2025-06-15T10:01:00Z',
    idempotencyKey: 'Reserve:r1:Change:1',
    ...overrides,
  };
}
