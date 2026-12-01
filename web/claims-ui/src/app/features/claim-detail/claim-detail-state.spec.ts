import { HttpErrorResponse, HttpStatusCode } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { Observable, of, throwError } from 'rxjs';
import { ClaimsService } from '../../api/claims.service';
import { ClaimDetail } from '../../api/models';
import { ClaimDetailState } from './claim-detail-state';

describe('ClaimDetailState', () => {
  let answer: () => Observable<ClaimDetail>;
  let requested: string[];

  function create(): ClaimDetailState {
    requested = [];
    TestBed.configureTestingModule({
      providers: [
        ClaimDetailState,
        {
          provide: ClaimsService,
          useValue: {
            get: (id: string) => {
              requested.push(id);
              return answer();
            },
          },
        },
      ],
    });
    return TestBed.inject(ClaimDetailState);
  }

  it('loads the claim and knows when it is locked', () => {
    answer = () => of({ id: 'c1', status: 'Closed' } as ClaimDetail);
    const state = create();

    state.load('c1');

    expect(state.claim()?.id).toBe('c1');
    expect(state.locked()).toBe(true);
    expect(state.loading()).toBe(false);
  });

  it('reloads the same claim after a command', () => {
    answer = () => of({ id: 'c1', status: 'Open' } as ClaimDetail);
    const state = create();

    state.load('c1');
    state.reload();

    expect(requested).toEqual(['c1', 'c1']);
    expect(state.locked()).toBe(false);
  });

  it('shows "not found" for a 404 and keeps nothing on screen', () => {
    answer = () => throwError(() => new HttpErrorResponse({ status: HttpStatusCode.NotFound }));
    const state = create();

    state.load('missing');

    expect(state.notFound()).toBe(true);
    expect(state.claim()).toBeNull();
  });

  it('keeps the claim on screen when a reload fails for another reason', () => {
    answer = () => of({ id: 'c1', status: 'Open' } as ClaimDetail);
    const state = create();
    state.load('c1');

    answer = () => throwError(() => new HttpErrorResponse({ status: 500 }));
    state.reload();

    expect(state.claim()?.id).toBe('c1');
    expect(state.notFound()).toBe(false);
  });
});
