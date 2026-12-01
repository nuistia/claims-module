import { convertToParamMap } from '@angular/router';
import { ClaimsDefaultPageSize } from '../../core/constants/claims-list';
import {
  ClaimsListState,
  NoFilters,
  fromIsoDate,
  hasActiveFilters,
  stateFromParams,
  toIsoDate,
  toListQuery,
  toQueryParams,
} from './claims-list-state';

const Default: ClaimsListState = { filters: NoFilters, page: 1, pageSize: ClaimsDefaultPageSize };

describe('claims list state', () => {
  describe('stateFromParams', () => {
    it('reads every filter of the URL (spec s.11.1)', () => {
      const state = stateFromParams(
        convertToParamMap({
          status: ['Draft', 'Open'],
          dateFrom: '2025-06-01',
          dateTo: '2025-06-30',
          assignedHandler: ' Claims ',
          causeOfLossCode: 'COL-FIRE',
          page: '3',
          pageSize: '50',
        }),
      );

      expect(state).toEqual({
        filters: {
          status: ['Draft', 'Open'],
          dateFrom: '2025-06-01',
          dateTo: '2025-06-30',
          assignedHandler: 'Claims',
          causeOfLossCode: 'COL-FIRE',
        },
        page: 3,
        pageSize: 50,
      });
    });

    it('gives the defaults for an empty URL', () => {
      expect(stateFromParams(convertToParamMap({}))).toEqual(Default);
    });

    it('drops unknown and repeated statuses', () => {
      const state = stateFromParams(convertToParamMap({ status: ['Open', 'Lost', 'Open'] }));
      expect(state.filters.status).toEqual(['Open']);
    });

    // Boundary values: pages start at 1; only the offered page sizes are kept.
    it.each([
      ['0', 1],
      ['1', 1],
      ['2', 2],
      ['-1', 1],
      ['1.5', 1],
      ['abc', 1],
    ])('page %s becomes %d', (page, expected) => {
      expect(stateFromParams(convertToParamMap({ page })).page).toBe(expected);
    });

    it.each([
      ['10', 10],
      ['100', 100],
      ['101', ClaimsDefaultPageSize],
      ['25', ClaimsDefaultPageSize],
      ['0', ClaimsDefaultPageSize],
    ])('page size %s becomes %d', (pageSize, expected) => {
      expect(stateFromParams(convertToParamMap({ pageSize })).pageSize).toBe(expected);
    });

    it.each(['2025-02-30', '2025-13-01', '15/06/2025', '2025-6-1', 'today'])(
      'ignores the bad date %s',
      (dateFrom) => {
        expect(stateFromParams(convertToParamMap({ dateFrom })).filters.dateFrom).toBeNull();
      },
    );
  });

  describe('toQueryParams', () => {
    it('removes empty filters, page 1 and the default page size from the URL', () => {
      const params = toQueryParams(Default);
      expect(Object.values(params).every((v) => v === null)).toBe(true);
    });

    it('round-trips through the URL', () => {
      const state: ClaimsListState = {
        filters: {
          status: ['Closed'],
          dateFrom: '2025-01-01',
          dateTo: null,
          assignedHandler: 'Handler',
          causeOfLossCode: null,
        },
        page: 2,
        pageSize: 50,
      };
      const params = Object.fromEntries(
        Object.entries(toQueryParams(state)).filter(([, v]) => v !== null),
      );

      expect(stateFromParams(convertToParamMap(params))).toEqual(state);
    });
  });

  it('builds the API query, leaving out empty filters (spec s.10.1)', () => {
    const query = toListQuery({
      ...Default,
      filters: { ...NoFilters, assignedHandler: '  ', causeOfLossCode: 'COL-FIRE' },
    });

    expect(query).toEqual({
      status: [],
      dateFrom: undefined,
      dateTo: undefined,
      assignedHandler: undefined,
      causeOfLossCode: 'COL-FIRE',
      page: 1,
      pageSize: ClaimsDefaultPageSize,
    });
  });

  it.each([
    [NoFilters, false],
    [{ ...NoFilters, assignedHandler: '   ' }, false],
    [{ ...NoFilters, status: ['Open' as const] }, true],
    [{ ...NoFilters, dateTo: '2025-01-01' }, true],
    [{ ...NoFilters, assignedHandler: 'a' }, true],
  ])('hasActiveFilters(%o) is %s', (filters, expected) => {
    expect(hasActiveFilters(filters)).toBe(expected);
  });

  it('keeps the picked calendar day when converting dates', () => {
    expect(toIsoDate(new Date(2025, 0, 5))).toBe('2025-01-05');
    expect(toIsoDate(fromIsoDate('2025-12-31'))).toBe('2025-12-31');
    expect(toIsoDate(null)).toBeNull();
  });
});
