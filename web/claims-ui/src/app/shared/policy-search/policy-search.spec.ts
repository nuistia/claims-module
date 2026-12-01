import { TestBed } from '@angular/core/testing';
import { Subject, of } from 'rxjs';
import { Policy } from '../../api/models';
import { PoliciesService } from '../../api/policies.service';
import { PolicySearchDebounceMs } from '../../core/constants/fnol-intake';
import { displayPolicy, policySearch } from './policy-search';

const Meridian = {
  id: 'p1',
  policyNumber: 'POL-2024-001001',
  clientName: 'Meridian Transport LLC',
} as Policy;

describe('policySearch', () => {
  let terms: string[];
  let lists: Policy[][];
  let values: Subject<Policy | string | null>;

  beforeEach(() => {
    vi.useFakeTimers();
    terms = [];
    lists = [];
    values = new Subject();
    TestBed.configureTestingModule({
      providers: [
        {
          provide: PoliciesService,
          useValue: {
            search: (term: string) => {
              terms.push(term);
              return of(term === 'zzz' ? [] : [Meridian]);
            },
          },
        },
      ],
    });
    TestBed.runInInjectionContext(() => policySearch(values).subscribe((list) => lists.push(list)));
  });

  afterEach(() => vi.useRealTimers());

  // The field is clicked before anything is typed: the list is already there.
  it('loads the first policies before the user types', () => {
    vi.advanceTimersByTime(PolicySearchDebounceMs);

    expect(terms).toEqual(['']);
    expect(lists).toEqual([[Meridian]]);
  });

  it('searches the typed term once the user pauses', () => {
    vi.advanceTimersByTime(PolicySearchDebounceMs);
    values.next('Mer');
    values.next('Meri');
    vi.advanceTimersByTime(PolicySearchDebounceMs);

    expect(terms).toEqual(['', 'Meri']);
  });

  it('lists the first policies again when the field is cleared', () => {
    vi.advanceTimersByTime(PolicySearchDebounceMs);
    values.next('Meri');
    vi.advanceTimersByTime(PolicySearchDebounceMs);
    values.next('  ');
    vi.advanceTimersByTime(PolicySearchDebounceMs);

    expect(terms).toEqual(['', 'Meri', '']);
  });

  it('does not search a picked policy', () => {
    vi.advanceTimersByTime(PolicySearchDebounceMs);
    values.next(Meridian);
    vi.advanceTimersByTime(PolicySearchDebounceMs);

    expect(terms).toEqual(['']);
  });
});

describe('displayPolicy', () => {
  it('shows number and client for a picked policy, the text otherwise', () => {
    expect(displayPolicy(Meridian)).toBe('POL-2024-001001 · Meridian Transport LLC');
    expect(displayPolicy('Mer')).toBe('Mer');
    expect(displayPolicy(null)).toBe('');
  });
});
