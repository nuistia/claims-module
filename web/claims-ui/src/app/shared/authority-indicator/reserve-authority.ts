import { RequiredAuthority, ReserveAuthorityLimits } from '../../api/models';

/**
 * Who must approve a reserve transaction of this amount (spec s.6.3), the same rule as the
 * backend's ReserveAuthorityPolicy: the threshold applies to the absolute amount of the one
 * transaction, so a decrease needs the same authority as an increase.
 */
export function requiredAuthorityFor(
  amount: number,
  limits: ReserveAuthorityLimits,
): RequiredAuthority {
  const size = Math.abs(amount);
  if (size <= limits.autoApprovalLimit) {
    return 'None';
  }

  return size <= limits.supervisorLimit ? 'Supervisor' : 'Manager';
}
