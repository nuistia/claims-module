/** A GUID as the API sends it. */
export type Guid = string;

/** A `DateTimeOffset` in ISO 8601 form, for example `2026-11-30T10:15:00+00:00`. */
export type IsoDateTime = string;

/** A `DateOnly` in ISO 8601 form, for example `2026-11-30`. */
export type IsoDate = string;

/** One page of a list with the total count for the paginator (spec s.11.1). */
export interface PagedResult<T> {
  items: T[];
  page: number;
  pageSize: number;
  totalCount: number;
  totalPages: number;
}

/** The error body of every failed request (spec s.10.4). */
export interface ProblemDetails {
  type: string;
  title: string;
  status: number;
  /** Messages per input field (for example `LossDate`), or per error code when no field applies. */
  errors?: Record<string, string[]>;
  traceId?: string;
}
