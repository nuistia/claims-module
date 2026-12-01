import { Guid, IsoDateTime } from './common.models';
import { ReserveComponentSummary } from './claim.models';
import {
  ApprovalStatus,
  PostingStatus,
  RequiredAuthority,
  ReserveComponentType,
  ReserveTransactionType,
} from './enums';

/** The Reserves tab (spec s.10.2, s.11.3). */
export interface ClaimReserves {
  /** Indemnity + Expense + ALAE balances. */
  totalReserves: number;
  reserveLimitOverride: boolean;
  components: ReserveComponentSummary[];
  /** Newest first. */
  transactions: ReserveTransaction[];
}

/** One row of the reserve history (spec s.9.6, s.11.3). */
export interface ReserveTransaction {
  id: Guid;
  reserveComponentId: Guid;
  componentType: ReserveComponentType;
  changeSequence: number;
  transactionType: ReserveTransactionType;
  /** Positive increases the balance, negative decreases it. */
  amount: number;
  currency: string;
  previousBalance: number | null;
  newBalance: number | null;
  changeReason: string;
  requiredAuthority: RequiredAuthority;
  approvalStatus: ApprovalStatus;
  submittedByUserId: Guid;
  submittedByName: string | null;
  submittedAt: IsoDateTime;
  approvedByUserId: Guid | null;
  approvedByName: string | null;
  approvedAt: IsoDateTime | null;
  rejectedByUserId: Guid | null;
  rejectedByName: string | null;
  rejectedAt: IsoDateTime | null;
  rejectionReason: string | null;
  cancelledAt: IsoDateTime | null;
  postingStatus: PostingStatus;
  postedAt: IsoDateTime | null;
  idempotencyKey: string;
}

/** `POST /api/claims/{id}/reserves` body (spec s.10.2). */
export interface SubmitReserveRequest {
  component: ReserveComponentType;
  /** Left out for a Reverse. */
  amount?: number | null;
  changeReason: string;
  /** Add when left out. */
  transactionType?: ReserveTransactionType;
}

/** `PUT /api/claims/{id}/reserves/{reserveId}` body: adds an Adjust transaction. */
export interface AdjustReserveRequest {
  amount: number;
  changeReason: string;
}

/** `POST .../reserves/{txnId}/reject` body (spec s.10.2). */
export interface RejectReserveRequest {
  rejectionReason: string;
}

/** Response of a submission or adjustment: the transaction and any warning, such as the $10M limit. */
export interface ReserveSubmission {
  transaction: ReserveTransaction;
  warnings: string[];
}
