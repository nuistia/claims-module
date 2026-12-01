import { UserRole } from '../../api/models';

/** A user of the role switcher. The API signs in seeded users by user name, without a password. */
export interface MockUser {
  userName: string;
  displayName: string;
  role: UserRole;
}

/**
 * The hard-coded users of the mock authentication (spec s.3, s.11.4; decisions.md F4). They match
 * the seeded AppUsers, so signing in as one gets a real token from `POST /api/auth/token`.
 */
export const MockUsers: readonly MockUser[] = [
  { userName: 'handler', displayName: 'Claims Handler', role: 'Handler' },
  { userName: 'supervisor', displayName: 'Claims Supervisor', role: 'Supervisor' },
  { userName: 'manager', displayName: 'Claims Manager', role: 'Manager' },
];

/** The user on a first visit: the role with the fewest rights. */
export const DefaultMockUser = MockUsers[0];
