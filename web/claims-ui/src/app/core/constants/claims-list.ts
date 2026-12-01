/** Page sizes the dashboard offers (spec s.11.1). The API allows 1 to 100 per page. */
export const ClaimsPageSizeOptions = [10, 20, 50, 100] as const;

/** The API's default page size (PagingLimits.DefaultPageSize), also the dashboard's. */
export const ClaimsDefaultPageSize = 20;

/** The first page; the API counts pages from 1, MatPaginator from 0. */
export const FirstPage = 1;

/** How long the filters wait after the last change before they reload the list, in milliseconds. */
export const ClaimsFilterDebounceMs = 300;

/** Query parameter names of the dashboard's URL. They match the API's, so a link reads the same. */
export const ClaimsListParams = {
  status: 'status',
  dateFrom: 'dateFrom',
  dateTo: 'dateTo',
  assignedHandler: 'assignedHandler',
  causeOfLossCode: 'causeOfLossCode',
  page: 'page',
  pageSize: 'pageSize',
} as const;

/** The table's columns, in order (spec s.11.1). */
export const ClaimsListColumns = [
  'claimNumber',
  'policyNumber',
  'clientName',
  'lossDate',
  'causeOfLoss',
  'status',
  'totalReserves',
] as const;

/** Texts of the dashboard. */
export const ClaimsListLabels = {
  title: 'Claims',
  logNewClaim: 'Log New Claim',
  clearFilters: 'Clear filters',
  slaBreached: 'SLA breached',
  slaBreachedHint: 'Not updated for 48 hours',
  emptyFiltered: 'No claims match these filters.',
  emptyFilteredHint: 'Try a wider date range or fewer statuses.',
  emptyAll: 'No claims yet.',
  emptyAllHint: 'Log the first notice of loss to get started.',
  anyCause: 'Any cause',
  invalidDateRange: 'The end date is before the start date.',
} as const;

/** "1 claim" / "128 claims". */
export function claimCountLabel(count: number): string {
  return `${count.toLocaleString()} ${count === 1 ? 'claim' : 'claims'}`;
}
