import { UserRole } from '../../api/models';

/** Each role's rank, the same as the backend's UserRole values: a higher role has every lower role's rights. */
export const RoleRank: Readonly<Record<UserRole, number>> = {
  Handler: 1,
  Supervisor: 2,
  Manager: 3,
};

/** True when `role` is `required` or higher. */
export function roleCovers(role: UserRole, required: UserRole): boolean {
  return RoleRank[role] >= RoleRank[required];
}
