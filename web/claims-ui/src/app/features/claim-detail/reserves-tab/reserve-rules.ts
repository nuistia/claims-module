import { AbstractControl, ValidationErrors, ValidatorFn } from '@angular/forms';
import { MaxReserveAmountExclusive } from '../../../core/constants/reserves';
import {
  Guid,
  RequiredAuthority,
  ReserveAuthorityLimits,
  ReserveComponentSummary,
  ReserveComponentType,
  ReserveTransaction,
  ReserveTransactionType,
  UserRole,
} from '../../../api/models';

// The reserve rules the Reserves tab shows before the API answers. The API checks them all again.

/** Why the viewer can't approve a pending transaction; null when they can. */
export type ApprovalBlock = 'role' | 'own' | 'authority' | null;

/**
 * Whether the viewer may approve or reject a pending transaction (spec s.6.3, s.7): a Supervisor
 * up to the supervisor tier, a Manager any amount, never their own submission (no self-approval).
 * A Handler gets 'role': the buttons are hidden for them (spec s.11.3).
 */
export function approvalBlock(
  transaction: ReserveTransaction,
  role: UserRole,
  userId: Guid | null,
): ApprovalBlock {
  if (role === 'Handler') {
    return 'role';
  }

  if (transaction.submittedByUserId === userId) {
    return 'own';
  }

  return canApproveTier(transaction.requiredAuthority, role) ? null : 'authority';
}

function canApproveTier(required: RequiredAuthority, role: UserRole): boolean {
  return required !== 'Manager' || role === 'Manager';
}

/** Retract is for the submitter's own pending transaction (spec s.11.3, BR-R-04). */
export function canRetract(transaction: ReserveTransaction, userId: Guid | null): boolean {
  return (
    transaction.approvalStatus === 'PendingApproval' && transaction.submittedByUserId === userId
  );
}

/**
 * Whether booking `amount` on the component would take the claim's approved total above the claim
 * total limit (spec s.8 ReserveAmount, BR-R-05), the same rule as the backend's
 * ReserveAuthorityPolicy.WouldExceedClaimTotal: only increases count, Subrogation Recoverable never
 * does, and a claim with the Manager's override has no limit. The API still accepts the submission
 * with a warning; the transaction can't be approved until the override is set.
 */
export function exceedsClaimTotal(
  component: ReserveComponentType | null,
  amount: number | null,
  approvedTotal: number,
  limits: ReserveAuthorityLimits | null,
  overrideSet: boolean,
): boolean {
  if (overrideSet || !limits || !component || amount === null || amount <= 0) {
    return false;
  }

  return component !== 'SubrogationRecoverable' && approvedTotal + amount > limits.claimTotalLimit;
}

/** The amount a transaction of this type would book: a Reverse books minus the balance. */
export function bookedAmount(
  type: ReserveTransactionType,
  amount: number | null,
  component: ReserveComponentSummary | undefined,
): number | null {
  if (type === 'Reverse') {
    return component ? -component.currentAmount : null;
  }

  return amount;
}

/**
 * The amount rules of spec s.8 and BR-R-01 for the Add Reserve panel's amount control: required
 * and not zero for Add and Adjust, below 10^15 in size (DECIMAL(19,4) holds 15 whole digits, as
 * the API checks), above zero for an Add (except Subrogation Recoverable, the one
 * component that may be negative). A Reverse takes no amount (decisions.md B20). The type and
 * component come from functions, so the validator reads the form's current values.
 */
export function reserveAmountValidator(
  type: () => ReserveTransactionType,
  component: () => ReserveComponentType | null,
): ValidatorFn {
  return (control: AbstractControl<number | null>): ValidationErrors | null => {
    const transactionType = type();
    if (transactionType === 'Reverse') {
      return null;
    }

    const amount = control.value;
    if (amount === null || amount === undefined || Number.isNaN(amount)) {
      return { required: true };
    }

    if (amount === 0) {
      return { amountZero: true };
    }

    if (Math.abs(amount) >= MaxReserveAmountExclusive) {
      return { amountTooLarge: true };
    }

    if (transactionType === 'Add' && component() !== 'SubrogationRecoverable' && amount < 0) {
      return { amountPositive: true };
    }

    return null;
  };
}
