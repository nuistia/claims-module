import { ParamMap, Params } from '@angular/router';
import { ClaimStatus, ClaimStatuses, IsoDate, ListClaimsQuery } from '../../api/models';
import {
  ClaimsDefaultPageSize,
  ClaimsListParams,
  ClaimsPageSizeOptions,
  FirstPage,
} from '../../core/constants/claims-list';

/** The dashboard's filter bar (spec s.11.1). Empty values mean "no filter". */
export interface ClaimsListFilters {
  status: ClaimStatus[];
  dateFrom: IsoDate | null;
  dateTo: IsoDate | null;
  /** Part of the assigned handler's name (decisions.md F1). */
  assignedHandler: string;
  causeOfLossCode: string | null;
}

/** Everything the URL holds: the filters and the page. */
export interface ClaimsListState {
  filters: ClaimsListFilters;
  page: number;
  pageSize: number;
}

export const NoFilters: ClaimsListFilters = {
  status: [],
  dateFrom: null,
  dateTo: null,
  assignedHandler: '',
  causeOfLossCode: null,
};

/** `yyyy-MM-dd`, the form of a DateOnly in the API and the URL. */
const IsoDatePattern = /^\d{4}-\d{2}-\d{2}$/;
const IsoDateLength = 10;
const MonthOffset = 1;
const TwoDigits = 2;

/**
 * Reads the dashboard's state from the URL. The URL can be typed or edited by hand, so anything
 * unknown (a status that doesn't exist, a page size the paginator doesn't offer, a bad date) falls
 * back to "no filter" or the default instead of reaching the API.
 */
export function stateFromParams(params: ParamMap): ClaimsListState {
  const statuses = params
    .getAll(ClaimsListParams.status)
    .filter((s): s is ClaimStatus => (ClaimStatuses as readonly string[]).includes(s));
  const page = Number(params.get(ClaimsListParams.page));
  const pageSize = Number(params.get(ClaimsListParams.pageSize));

  return {
    filters: {
      status: [...new Set(statuses)],
      dateFrom: validIsoDate(params.get(ClaimsListParams.dateFrom)),
      dateTo: validIsoDate(params.get(ClaimsListParams.dateTo)),
      assignedHandler: params.get(ClaimsListParams.assignedHandler)?.trim() ?? '',
      causeOfLossCode: params.get(ClaimsListParams.causeOfLossCode) || null,
    },
    page: Number.isInteger(page) && page >= FirstPage ? page : FirstPage,
    pageSize: (ClaimsPageSizeOptions as readonly number[]).includes(pageSize)
      ? pageSize
      : ClaimsDefaultPageSize,
  };
}

/**
 * The URL's query parameters for a state. Empty filters, the first page and the default page size
 * become `null`, which removes them from the URL, so a plain dashboard keeps a plain `/claims`.
 */
export function toQueryParams(state: ClaimsListState): Params {
  const { filters } = state;
  return {
    [ClaimsListParams.status]: filters.status.length > 0 ? filters.status : null,
    [ClaimsListParams.dateFrom]: filters.dateFrom,
    [ClaimsListParams.dateTo]: filters.dateTo,
    [ClaimsListParams.assignedHandler]: filters.assignedHandler.trim() || null,
    [ClaimsListParams.causeOfLossCode]: filters.causeOfLossCode,
    [ClaimsListParams.page]: state.page > FirstPage ? state.page : null,
    [ClaimsListParams.pageSize]: state.pageSize !== ClaimsDefaultPageSize ? state.pageSize : null,
  };
}

/** The `GET /api/claims` query for a state (spec s.10.1). */
export function toListQuery(state: ClaimsListState): ListClaimsQuery {
  const { filters } = state;
  return {
    status: filters.status,
    dateFrom: filters.dateFrom ?? undefined,
    dateTo: filters.dateTo ?? undefined,
    assignedHandler: filters.assignedHandler.trim() || undefined,
    causeOfLossCode: filters.causeOfLossCode ?? undefined,
    page: state.page,
    pageSize: state.pageSize,
  };
}

export function hasActiveFilters(filters: ClaimsListFilters): boolean {
  return (
    filters.status.length > 0 ||
    filters.dateFrom !== null ||
    filters.dateTo !== null ||
    filters.assignedHandler.trim() !== '' ||
    filters.causeOfLossCode !== null
  );
}

/** Two states ask the API for the same page. */
export function sameState(a: ClaimsListState, b: ClaimsListState): boolean {
  return JSON.stringify(toQueryParams(a)) === JSON.stringify(toQueryParams(b));
}

/**
 * The calendar day the user picked, as `yyyy-MM-dd`. The date picker gives a local midnight, so
 * the local date parts are the day the user saw (`toISOString()` would shift it to UTC).
 */
export function toIsoDate(date: Date | null): IsoDate | null {
  if (!date || Number.isNaN(date.getTime())) {
    return null;
  }

  const month = String(date.getMonth() + MonthOffset).padStart(TwoDigits, '0');
  const day = String(date.getDate()).padStart(TwoDigits, '0');
  return `${date.getFullYear()}-${month}-${day}`;
}

/** A `yyyy-MM-dd` day as a local Date, for the date picker. */
export function fromIsoDate(value: IsoDate | null): Date | null {
  if (!value) {
    return null;
  }

  const [year, month, day] = value.split('-').map(Number);
  return new Date(year, month - MonthOffset, day);
}

function validIsoDate(value: string | null): IsoDate | null {
  if (!value || value.length !== IsoDateLength || !IsoDatePattern.test(value)) {
    return null;
  }

  // Rejects days that don't exist, such as 2025-02-30, which Date would roll over to March.
  return toIsoDate(fromIsoDate(value)) === value ? value : null;
}
