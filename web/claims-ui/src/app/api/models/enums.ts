// The API sends enums as their names (JsonStringEnumConverter). Each list keeps the backend's order,
// so dropdowns show the values in the same order as the domain.

export const ClaimStatuses = [
  'Draft',
  'Open',
  'UnderInvestigation',
  'PendingPayment',
  'Closed',
  'Reopened',
  'Withdrawn',
] as const;
export type ClaimStatus = (typeof ClaimStatuses)[number];

export const ClaimSeverities = ['Minor', 'Standard', 'Critical', 'Catastrophic'] as const;
export type ClaimSeverity = (typeof ClaimSeverities)[number];

export const PartyRoles = ['Claimant', 'Insured', 'ThirdParty', 'Witness', 'Attorney'] as const;
export type PartyRole = (typeof PartyRoles)[number];

export const PartyTypes = ['Person', 'Company'] as const;
export type PartyType = (typeof PartyTypes)[number];

export const AssetTypes = ['Vehicle', 'Property', 'Person', 'Equipment', 'Other'] as const;
export type AssetType = (typeof AssetTypes)[number];

export const ValidationSeverities = ['Warning', 'Critical'] as const;
export type ValidationSeverity = (typeof ValidationSeverities)[number];

export const ValidationIssueStatuses = ['Open', 'Acknowledged', 'Resolved', 'Waived'] as const;
export type ValidationIssueStatus = (typeof ValidationIssueStatuses)[number];

export const PerilCategories = [
  'Property',
  'Auto',
  'Liability',
  'Weather',
  'Equipment',
  'Crime',
  'General',
] as const;
export type PerilCategory = (typeof PerilCategories)[number];

export const PolicyStatuses = ['Active', 'Expired', 'Cancelled'] as const;
export type PolicyStatus = (typeof PolicyStatuses)[number];

export const DocumentTypes = [
  'PoliceReport',
  'MedicalReport',
  'Invoice',
  'Estimate',
  'Photo',
  'Correspondence',
  'Other',
] as const;
export type DocumentType = (typeof DocumentTypes)[number];

export const ReserveComponentTypes = [
  'Indemnity',
  'Expense',
  'ALAE',
  'SubrogationRecoverable',
] as const;
export type ReserveComponentType = (typeof ReserveComponentTypes)[number];

export const ReserveComponentStatuses = ['Active', 'Closed'] as const;
export type ReserveComponentStatus = (typeof ReserveComponentStatuses)[number];

export const ReserveTransactionTypes = ['Add', 'Adjust', 'Reverse'] as const;
export type ReserveTransactionType = (typeof ReserveTransactionTypes)[number];

export const ApprovalStatuses = [
  'AutoApproved',
  'PendingApproval',
  'Approved',
  'Rejected',
  'Cancelled',
] as const;
export type ApprovalStatus = (typeof ApprovalStatuses)[number];

export const PostingStatuses = [
  'NotApplicable',
  'Pending',
  'Posted',
  'Failed',
  'Cancelled',
] as const;
export type PostingStatus = (typeof PostingStatuses)[number];

export const RequiredAuthorities = ['None', 'Supervisor', 'Manager'] as const;
export type RequiredAuthority = (typeof RequiredAuthorities)[number];

export const UserRoles = ['Handler', 'Supervisor', 'Manager'] as const;
export type UserRole = (typeof UserRoles)[number];
