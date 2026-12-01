import { IsoDate, Guid } from './common.models';
import { ClaimStatus, PerilCategory, PolicyStatus, UserRole } from './enums';

/** `GET /api/reference/cause-of-loss-codes` row (spec s.5.6, s.10.3). */
export interface CauseOfLossCode {
  code: string;
  name: string;
  perilCategory: PerilCategory;
  description: string | null;
}

/** A claim status and where it can go next (spec s.4.2, s.10.3). */
export interface ClaimStatusInfo {
  status: ClaimStatus;
  nextStatuses: ClaimStatusTransition[];
}

/** A permitted move and the lowest role that may make it. */
export interface ClaimStatusTransition {
  status: ClaimStatus;
  requiredRole: UserRole;
}

/** The reserve authority limits the API applies (spec s.6.3, BR-R-05). */
export interface ReserveAuthorityLimits {
  autoApprovalLimit: number;
  supervisorLimit: number;
  claimTotalLimit: number;
  currency: string;
}

/** A simulated policy (spec s.6, s.10.3). */
export interface Policy {
  id: Guid;
  policyNumber: string;
  clientName: string;
  effectiveDate: IsoDate;
  expirationDate: IsoDate;
  status: PolicyStatus;
  coverageTypes: string[];
}
