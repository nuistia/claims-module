import { Guid, IsoDate, IsoDateTime } from './common.models';
import {
  AssetType,
  ClaimSeverity,
  ClaimStatus,
  DocumentType,
  PartyRole,
  PartyType,
  ReserveComponentStatus,
  ReserveComponentType,
  ValidationIssueStatus,
  ValidationSeverity,
} from './enums';

/** One dashboard row (spec s.10.1, s.11.1). */
export interface ClaimSummary {
  id: Guid;
  claimNumber: string;
  policyNumber: string | null;
  clientName: string | null;
  lossDate: IsoDateTime;
  causeOfLossCode: string;
  causeOfLossName: string | null;
  status: ClaimStatus;
  severity: ClaimSeverity;
  reportedDate: IsoDateTime;
  assignedHandlerId: Guid | null;
  assignedHandlerName: string | null;
  totalReserves: number;
  lastUpdatedAt: IsoDateTime;
  /** Derived by the API, never stored. */
  isSlaBreached: boolean;
}

/** `GET /api/claims` filters (spec s.10.1, s.11.1). Every one is optional; they combine with AND. */
export interface ListClaimsQuery {
  status?: ClaimStatus[];
  dateFrom?: IsoDate;
  dateTo?: IsoDate;
  assignedHandlerId?: Guid;
  /** Part of the assigned handler's name: the dashboard's handler search (decisions.md F1). */
  assignedHandler?: string;
  causeOfLossCode?: string;
  policyId?: Guid;
  /** Part of a claim number or a client name. */
  search?: string;
  page?: number;
  pageSize?: number;
}

/** The claim detail screen in one call (spec s.10.1, s.11.3). */
export interface ClaimDetail {
  id: Guid;
  claimNumber: string;
  policyId: Guid | null;
  policyNumber: string | null;
  clientName: string | null;
  status: ClaimStatus;
  severity: ClaimSeverity;
  reportedDate: IsoDateTime;
  assignedHandlerId: Guid | null;
  assignedHandlerName: string | null;
  closedAt: IsoDateTime | null;
  closureReason: string | null;
  notes: string | null;
  reserveLimitOverride: boolean;
  lastUpdatedAt: IsoDateTime;
  isSlaBreached: boolean;
  lossEvent: LossEvent;
  parties: ClaimParty[];
  riskObjects: RiskObject[];
  validationIssues: ValidationIssue[];
  totalReserves: number;
  reserves: ReserveComponentSummary[];
  documents: ClaimDocument[];
  recentAuditEntries: AuditEntry[];
}

export interface LossEvent {
  lossDate: IsoDateTime;
  lossDescription: string;
  lossLocation: string | null;
  causeOfLossCode: string;
  causeOfLossName: string | null;
  estimatedLossAmount: number | null;
  estimatedLossCurrency: string | null;
  reportDate: IsoDateTime;
  policeReportNumber: string | null;
}

export interface ClaimParty {
  id: Guid;
  partyRole: PartyRole;
  partyType: PartyType;
  firstName: string | null;
  lastName: string | null;
  companyName: string | null;
  contactEmail: string | null;
  contactPhone: string | null;
  notes: string | null;
  isActive: boolean;
}

export interface RiskObject {
  id: Guid;
  assetType: AssetType;
  assetDescription: string;
  damageDescription: string | null;
  assetReference: string | null;
  isPrimary: boolean;
}

export interface ValidationIssue {
  id: Guid;
  code: string;
  severity: ValidationSeverity;
  message: string;
  status: ValidationIssueStatus;
  raisedAt: IsoDateTime;
  acknowledgedAt: IsoDateTime | null;
  resolvedAt: IsoDateTime | null;
  waivedAt: IsoDateTime | null;
  waiveReason: string | null;
}

/** One summary card on the Reserves tab (spec s.11.3). */
export interface ReserveComponentSummary {
  id: Guid;
  componentType: ReserveComponentType;
  currency: string;
  currentAmount: number;
  /** Sum of the transactions waiting for approval. */
  pendingAmount: number;
  status: ReserveComponentStatus;
}

/** Document metadata on the claim detail; download links come from the documents endpoint. */
export interface ClaimDocument {
  id: Guid;
  documentType: DocumentType;
  documentName: string;
  contentType: string;
  fileSizeBytes: number;
  uploadedAt: IsoDateTime;
  uploadedByUserId: Guid;
}

/** One audit log entry (spec s.11.3 tab 5). The log is append-only. */
export interface AuditEntry {
  id: Guid;
  eventType: string;
  description: string;
  oldValue: string | null;
  newValue: string | null;
  relatedEntityId: Guid | null;
  relatedEntityType: string | null;
  correlationId: Guid | null;
  createdAt: IsoDateTime;
  /** Null for work done by a background job. */
  createdByUserId: Guid | null;
  createdByName: string | null;
}

/** `POST /api/claims` body: the whole FNOL intake in one request (spec s.5.2, s.10.1). */
export interface CreateClaimCommand {
  /** Null for "Unknown Policy" intake. */
  policyId: Guid | null;
  lossDate: IsoDateTime;
  lossDescription: string;
  causeOfLossCode: string;
  lossLocation?: string | null;
  estimatedLossAmount?: number | null;
  policeReportNumber?: string | null;
  severity?: ClaimSeverity | null;
  parties: NewClaimParty[];
  riskObjects: NewRiskObject[];
  initialReserve?: NewInitialReserve | null;
}

/** A party added at intake or later (spec s.9.3). */
export interface NewClaimParty {
  role: PartyRole;
  type: PartyType;
  firstName?: string | null;
  lastName?: string | null;
  companyName?: string | null;
  email?: string | null;
  phone?: string | null;
  notes?: string | null;
}

/** A damaged asset added at intake (spec s.9.4). */
export interface NewRiskObject {
  assetType: AssetType;
  assetDescription: string;
  damageDescription?: string | null;
  assetReference?: string | null;
  isPrimary: boolean;
}

/** The optional initial reserve at intake (spec s.11.2 step 3). */
export interface NewInitialReserve {
  component: ReserveComponentType;
  amount: number;
}

/**
 * A validation issue the claim would get at intake: a `POST /api/claims/intake-check` row
 * (decisions.md F2; not in spec s.10.1). Nothing is saved.
 */
export interface IntakeIssue {
  code: string;
  severity: ValidationSeverity;
  message: string;
}

/** `POST /api/claims/{id}/parties` response. */
export interface AddedParty {
  partyId: Guid;
}

/** `PUT /api/claims/{id}/status` body (spec s.10.1). */
export interface ChangeStatusRequest {
  targetStatus: ClaimStatus;
  reason?: string | null;
  /** Closing a claim whose reserves still hold a balance needs this confirmation. */
  confirmOpenReserves?: boolean;
}
