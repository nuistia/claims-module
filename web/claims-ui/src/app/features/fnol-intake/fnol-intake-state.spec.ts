import { TestBed } from '@angular/core/testing';
import { FnolSteps } from '../../core/constants/fnol-intake';
import { ServerErrorKey } from '../../shared/forms/server-errors';
import { createPartyForm } from '../../shared/party-form/party-form';
import { FnolIntakeState } from './fnol-intake-state';

describe('FnolIntakeState', () => {
  let state: FnolIntakeState;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [FnolIntakeState] });
    state = TestBed.inject(FnolIntakeState);
  });

  it('creates one idempotency key per form (decisions.md F9)', () => {
    expect(state.idempotencyKey).toMatch(/^[0-9a-f-]{36}$/);
    expect(TestBed.inject(FnolIntakeState).idempotencyKey).toBe(state.idempotencyKey);
  });

  describe('Unknown Policy (spec s.11.2; ARCHITECTURE 10, item 4)', () => {
    it('disables the policy search and the initial reserve, and clears the reserve', () => {
      state.reserve.controls.initialReserve.setValue({ component: 'Indemnity', amount: 500 });

      state.lossDetails.controls.unknownPolicy.setValue(true);

      expect(state.lossDetails.controls.policy.disabled).toBe(true);
      expect(state.reserve.controls.initialReserve.disabled).toBe(true);
      expect(state.reserve.controls.initialReserve.getRawValue()).toEqual({
        component: null,
        amount: null,
      });
    });

    it('enables both again when turned off', () => {
      state.lossDetails.controls.unknownPolicy.setValue(true);
      state.lossDetails.controls.unknownPolicy.setValue(false);

      expect(state.lossDetails.controls.policy.enabled).toBe(true);
      expect(state.reserve.controls.initialReserve.enabled).toBe(true);
    });
  });

  it('re-checks the loss date when the time changes', () => {
    const { lossDate, lossTime } = state.lossDetails.controls;
    const future = new Date(Date.now() + 60 * 60_000);
    lossDate.setValue(future);
    lossTime.setValue(new Date(0, 0, 1, 0, 0));
    expect(lossDate.hasError('inFuture')).toBe(false);

    lossTime.setValue(future);

    expect(lossDate.hasError('inFuture')).toBe(future.getDate() === new Date().getDate());
  });

  describe('canCreate (spec s.11.2: disabled until steps 1 and 2 are valid)', () => {
    it('is false for an empty form', () => {
      state.lossDetails.updateValueAndValidity();

      expect(state.canCreate()).toBe(false);
    });
  });

  describe('showServerErrors (spec s.11.2: inline and at the top of the step)', () => {
    it('puts each message on its field and at the top of that step', () => {
      state.partiesAndRisks.controls.parties.push(createPartyForm());

      const first = state.showServerErrors({
        type: 'validation',
        title: 'Invalid',
        status: 422,
        errors: {
          'Parties[0].Email': ['Email address is not valid.'],
          'InitialReserve.Amount': ['Reserve amount must be greater than zero.'],
        },
      });

      expect(first).toBe(FnolSteps.partiesAndRisks);
      expect(
        state.partiesAndRisks.controls.parties.at(0).controls.email.getError(ServerErrorKey),
      ).toBe('Email address is not valid.');
      expect(state.reserve.controls.initialReserve.controls.amount.getError(ServerErrorKey)).toBe(
        'Reserve amount must be greater than zero.',
      );
      expect(state.stepMessages()).toEqual([
        [],
        ['Email address is not valid.'],
        ['Reserve amount must be greater than zero.'],
      ]);
    });

    it('maps PolicyId onto the policy search', () => {
      const first = state.showServerErrors({
        type: 'validation',
        title: 'Invalid',
        status: 422,
        errors: { PolicyId: ['Policy not found.'] },
      });

      expect(first).toBe(FnolSteps.lossDetails);
      expect(state.lossDetails.controls.policy.getError(ServerErrorKey)).toBe('Policy not found.');
    });

    it('puts a message with no field at the top of the last step', () => {
      const first = state.showServerErrors({
        type: 'validation',
        title: 'Invalid',
        status: 422,
        errors: { RESERVE_LIMIT: ['Claim total would exceed the limit.'] },
      });

      expect(first).toBe(FnolSteps.reserveAndReview);
      expect(state.stepMessages()[FnolSteps.reserveAndReview]).toEqual([
        'Claim total would exceed the limit.',
      ]);
    });
  });
});
