import { ClaimDetailTab } from './claim-detail';

/** Page sizes of the Audit Log tab; the API allows 1 to 100 per page. */
export const AuditPageSizeOptions = [10, 20, 50] as const;

/** The API's default page size (PagingLimits.DefaultPageSize). */
export const AuditDefaultPageSize = 20;

/**
 * Where an entry's related entity is shown (spec s.11.3 tab 5, "related entity link"). The keys are
 * the API's entity type names; an entry of another type, or with none, has no link.
 */
export const RelatedEntityTabs: Readonly<Record<string, ClaimDetailTab>> = {
  ReserveTransaction: 'reserves',
  ClaimDocument: 'documents',
  ClaimParty: 'parties',
  ClaimValidationIssue: 'overview',
  Policy: 'overview',
};

/** The link text of each related entity type. */
export const RelatedEntityLabels: Readonly<Record<string, string>> = {
  ReserveTransaction: 'Reserve',
  ClaimDocument: 'Document',
  ClaimParty: 'Party',
  ClaimValidationIssue: 'Validation issue',
  Policy: 'Policy',
};

/** Words of event type codes that stay in capitals on the badge. */
export const AuditAcronyms: readonly string[] = ['SLA', 'GL'];

/** Texts of the Audit Log tab. */
export const AuditLabels = {
  title: 'Audit log',
  readOnly: 'The audit log is append-only: entries cannot be edited or deleted.',
  noEntries: 'No audit entries yet.',
  system: 'System',
  related: 'Related',
} as const;
