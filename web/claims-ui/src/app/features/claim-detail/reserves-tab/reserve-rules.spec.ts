import { FormControl } from '@angular/forms';
import {
  ReserveComponentType,
  ReserveTransaction,
  ReserveTransactionType,
  UserRole,
} from '../../../api/models';
import { reserveTransaction } from '../testing';
import { MaxReserveAmountExclusive } from '../../../core/constants/reserves';
import {
  approvalBlock,
  bookedAmount,
  canRetract,
  exceedsClaimTotal,
  reserveAmountValidator,
} from './reserve-rules';

const SpecLimits = {
  autoApprovalLimit: 10_000,
  supervisorLimit: 100_000,
  claimTotalLimit: 10_000_000,
  currency: 'USD',
};

const Me = 'u-me';
const Other = 'u-other';

describe('reserve rules', () => {
  describe('approvalBlock', () => {
    function pending(overrides: Partial<ReserveTransaction>): ReserveTransaction {
      return reserveTransaction({ approvalStatus: 'PendingApproval', ...overrides });
    }

    // Spec s.6.3 tiers and s.7 (no self-approval); spec s.11.3: only Supervisor or Manager.
    it.each([
      ['Handler', 'Supervisor', Other, 'role'],
      ['Handler', 'Manager', Other, 'role'],
      ['Supervisor', 'Supervisor', Other, null],
      ['Supervisor', 'Manager', Other, 'authority'],
      ['Manager', 'Supervisor', Other, null],
      ['Manager', 'Manager', Other, null],
      ['Supervisor', 'Supervisor', Me, 'own'],
      ['Manager', 'Manager', Me, 'own'],
    ] as const)('%s on a %s row submitted by %s: %s', (role, required, submitter, expected) => {
      const transaction = pending({ requiredAuthority: required, submittedByUserId: submitter });

      expect(approvalBlock(transaction, role as UserRole, Me)).toBe(expected);
    });
  });

  describe('canRetract', () => {
    it('lets the submitter retract their own pending transaction', () => {
      const transaction = reserveTransaction({
        approvalStatus: 'PendingApproval',
        submittedByUserId: Me,
      });

      expect(canRetract(transaction, Me)).toBe(true);
    });

    it.each([
      ['another user', 'PendingApproval', Other],
      ['an approved one', 'Approved', Me],
      ['an auto-approved one', 'AutoApproved', Me],
      ['a rejected one', 'Rejected', Me],
      ['an already retracted one', 'Cancelled', Me],
    ] as const)('does not offer it for %s', (_, status, submitter) => {
      const transaction = reserveTransaction({
        approvalStatus: status,
        submittedByUserId: submitter,
      });

      expect(canRetract(transaction, Me)).toBe(false);
    });

    it('does not offer it before the user is known', () => {
      expect(
        canRetract(
          reserveTransaction({ approvalStatus: 'PendingApproval', submittedByUserId: Me }),
          null,
        ),
      ).toBe(false);
    });
  });

  describe('bookedAmount', () => {
    const component = {
      id: 'r1',
      componentType: 'Indemnity',
      currency: 'USD',
      currentAmount: 25_000,
      pendingAmount: 0,
      status: 'Active',
    } as const;

    it('books minus the balance for a Reverse (decisions.md B20)', () => {
      expect(bookedAmount('Reverse', 999, component)).toBe(-25_000);
    });

    it('has nothing to book for a Reverse of a component that has no balance yet', () => {
      expect(bookedAmount('Reverse', null, undefined)).toBeNull();
    });

    it.each(['Add', 'Adjust'] as const)('books the typed amount for %s', (type) => {
      expect(bookedAmount(type, 1_500, component)).toBe(1_500);
    });
  });

  describe('reserveAmountValidator', () => {
    function errors(
      type: ReserveTransactionType,
      component: ReserveComponentType,
      amount: number | null,
    ) {
      const control = new FormControl<number | null>(amount, {
        validators: reserveAmountValidator(
          () => type,
          () => component,
        ),
      });
      return control.errors;
    }

    // BR-R-01 boundary values: 0.01 is the smallest valid Add, 0 and below are not.
    it.each([
      ['Add', 'Indemnity', 0.01, null],
      ['Add', 'Indemnity', 0, { amountZero: true }],
      ['Add', 'Indemnity', -0.01, { amountPositive: true }],
      ['Add', 'Indemnity', null, { required: true }],
      ['Add', 'SubrogationRecoverable', -500, null],
      ['Adjust', 'Expense', -0.01, null],
      ['Adjust', 'Expense', 0, { amountZero: true }],
      ['Adjust', 'Expense', null, { required: true }],
      ['Reverse', 'ALAE', null, null],
      // DECIMAL(19,4): 15 whole digits, the API's limit.
      ['Add', 'Indemnity', MaxReserveAmountExclusive - 1, null],
      ['Add', 'Indemnity', MaxReserveAmountExclusive, { amountTooLarge: true }],
      ['Adjust', 'Expense', -MaxReserveAmountExclusive, { amountTooLarge: true }],
    ] as const)('%s on %s with %s', (type, component, amount, expected) => {
      expect(errors(type, component, amount)).toEqual(expected);
    });
  });

  describe('exceedsClaimTotal', () => {
    // Spec s.8 / BR-R-05 boundary: exactly $10M is allowed, one cent more warns.
    it.each([
      ['Indemnity', 1_000_000, 9_000_000, false],
      ['Indemnity', 1_000_000.01, 9_000_000, true],
      ['ALAE', 30_000_000_000_000, 0, true],
      ['SubrogationRecoverable', 30_000_000, 0, false],
      ['Expense', -5_000_000, 12_000_000, false],
    ] as const)('%s %d on a %d total: %s', (component, amount, total, expected) => {
      expect(exceedsClaimTotal(component, amount, total, SpecLimits, false)).toBe(expected);
    });

    it('does not warn once the Manager override is set', () => {
      expect(exceedsClaimTotal('Indemnity', 20_000_000, 0, SpecLimits, true)).toBe(false);
    });

    it('does not warn before the limits or an amount are known', () => {
      expect(exceedsClaimTotal('Indemnity', 20_000_000, 0, null, false)).toBe(false);
      expect(exceedsClaimTotal('Indemnity', null, 0, SpecLimits, false)).toBe(false);
      expect(exceedsClaimTotal(null, 20_000_000, 0, SpecLimits, false)).toBe(false);
    });
  });
});
